using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.DomainModels.Warehouse;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    /// <summary>
    /// Đối soát sao kê ngân hàng Partner — Phase 7.
    /// Import chỉ ghi PartnerBankTransactions; KHÔNG tự tạo/xác nhận phiếu thu.
    /// Ghép thủ công → PartnerPayment Pending (tạo mới hoặc có sẵn);
    /// xác nhận luôn đi qua IPartnerFinanceService.ConfirmReceipt hiện có.
    /// Chống trùng: duy nhất (AccountIdentifier, Fingerprint) + FinancialRequests idempotency.
    /// </summary>
    public class PartnerBankReconciliationService : IPartnerBankReconciliationService
    {
        private static readonly CultureInfo VndCulture = CultureInfo.GetCultureInfo("vi-VN");

        private const int MaxImportRows = 5000;

        private readonly ShopDbContext _context;
        private readonly IPartnerFinanceService _finance;
        private readonly IPartnerEmailNotifier? _email;

        public PartnerBankReconciliationService(ShopDbContext context, IPartnerFinanceService finance,
            IPartnerEmailNotifier? emailNotifier = null)
        {
            _context = context;
            _finance = finance;
            _email = emailNotifier;
        }

        // ================= PARSE (không ghi DB) =================

        public PartnerBankParseResult ParseStatement(string csvContent)
        {
            var result = new PartnerBankParseResult();
            if (string.IsNullOrWhiteSpace(csvContent))
            {
                result.Message = "File trống.";
                return result;
            }

            var lines = csvContent.Replace("\r\n", "\n").Replace('\r', '\n')
                .Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)).ToList();
            if (lines.Count == 0)
            {
                result.Message = "File không có dòng dữ liệu.";
                return result;
            }

            var delimiter = lines[0].Contains(';') ? ';' : ',';
            var header = SplitCsvLine(lines[0], delimiter);
            var map = MapColumns(header);
            if (map.Date < 0 || (map.Amount < 0 && map.Credit < 0 && map.Debit < 0))
            {
                result.Message =
                    "Không nhận diện được cột. Cần tối thiểu cột Ngày và Số tiền " +
                    "(hoặc cột Ghi nợ/Ghi có). Xem mẫu file hướng dẫn.";
                return result;
            }

            var rows = new List<PartnerBankStatementRow>();
            for (var i = 1; i < lines.Count; i++)
            {
                var cells = SplitCsvLine(lines[i], delimiter);
                var row = new PartnerBankStatementRow { RowNumber = i + 1 };

                var dateRaw = Cell(cells, map.Date);
                if (!TryParseBankDate(dateRaw, out var date))
                    row.Error = $"Ngày không hợp lệ: '{dateRaw}'";
                else row.Date = date;

                decimal amount = 0;
                int direction = PartnerBankTxnDirections.Credit;
                if (map.Credit >= 0 || map.Debit >= 0)
                {
                    // Sao kê tách cột Nợ/Có: Có = tiền vào, Nợ = tiền ra.
                    var creditRaw = Cell(cells, map.Credit);
                    var debitRaw = Cell(cells, map.Debit);
                    var creditAmt = TryParseAmount(creditRaw, out var c) ? c : 0m;
                    var debitAmt = TryParseAmount(debitRaw, out var d) ? d : 0m;
                    if (creditAmt > 0 && debitAmt > 0)
                        row.Error = "Dòng có đồng thời giá trị Nợ và Có.";
                    else if (creditAmt > 0) { amount = creditAmt; direction = PartnerBankTxnDirections.Credit; }
                    else if (debitAmt > 0) { amount = debitAmt; direction = PartnerBankTxnDirections.Debit; }
                    else row.Error = "Dòng không có giá trị Nợ/Có.";
                }
                else
                {
                    var amountRaw = Cell(cells, map.Amount);
                    if (!TryParseAmount(amountRaw, out var a))
                        row.Error = $"Số tiền không hợp lệ: '{amountRaw}'";
                    else if (a == 0m) row.Error = "Số tiền bằng 0.";
                    else
                    {
                        amount = Math.Abs(a);
                        direction = a < 0 ? PartnerBankTxnDirections.Debit : PartnerBankTxnDirections.Credit;
                    }
                }
                row.Amount = amount;
                row.Direction = direction;
                row.Description = Trunc(Cell(cells, map.Description), 1000);
                row.Reference = Trunc(Cell(cells, map.Reference), 100);
                row.Counterparty = Trunc(Cell(cells, map.Counterparty), 500);

                if (row.Error == null)
                {
                    if (direction == PartnerBankTxnDirections.Credit) result.CreditCount++;
                    else result.DebitCount++;
                }
                else result.ErrorCount++;
                rows.Add(row);
            }

            if (rows.Count == 0)
            {
                result.Message = "File không có dòng dữ liệu hợp lệ.";
                return result;
            }
            if (rows.Count > MaxImportRows)
            {
                result.Message = $"File vượt quá {MaxImportRows} dòng — vui lòng chia nhỏ file.";
                return result;
            }

            result.Success = true;
            result.Rows = rows;
            result.Message = $"Đã đọc {rows.Count} dòng " +
                $"({result.CreditCount} tiền vào, {result.DebitCount} tiền ra, {result.ErrorCount} lỗi).";
            return result;
        }

        // ---------- Hàm hỗ trợ CSV ----------

        private sealed class ColumnMap
        {
            public int Date = -1, Amount = -1, Credit = -1, Debit = -1,
                Description = -1, Reference = -1, Counterparty = -1;
        }

        private static ColumnMap MapColumns(string[] header)
        {
            var map = new ColumnMap();
            for (var i = 0; i < header.Length; i++)
            {
                var h = NormalizeHeader(header[i]);
                var words = new HashSet<string>(h.Split(' ', StringSplitOptions.RemoveEmptyEntries));
                if (map.Date < 0 && IsAny(words, "ngay", "date", "ngay giao dich", "transaction date", "ngay gd")) map.Date = i;
                else if (map.Amount < 0 && IsAny(words, "so tien", "amount", "gia tri", "value")) map.Amount = i;
                else if (map.Credit < 0 && IsAny(words, "ghi co", "co", "credit")) map.Credit = i;
                else if (map.Debit < 0 && IsAny(words, "ghi no", "no", "debit")) map.Debit = i;
                else if (map.Description < 0 && IsAny(words, "noi dung", "description", "dien giai", "memo", "content", "chi tiet")) map.Description = i;
                else if (map.Reference < 0 && IsAny(words, "ma giao dich", "reference", "ma gd", "so tham chieu", "transaction id", "ref", "ma gd ngan hang")) map.Reference = i;
                else if (map.Counterparty < 0 && IsAny(words, "doi tac", "counterparty", "nguoi chuyen", "ten nguoi chuyen", "sender", "nguoi nhan")) map.Counterparty = i;
            }
            return map;
        }

        /// <summary>Khớp theo tập từ: mọi từ của alias phải nằm trong tập từ của header.</summary>
        private static bool IsAny(HashSet<string> headerWords, params string[] aliases) =>
            aliases.Any(a => a.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .All(w => headerWords.Contains(w)));

        private static string NormalizeHeader(string s)
        {
            var t = s.Trim().ToLowerInvariant();
            // Bỏ dấu tiếng Việt để so khớp alias không dấu.
            var normalized = t.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (var c in normalized)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            return sb.ToString().Replace(" ", " ").Trim();
        }

        private static string[] SplitCsvLine(string line, char delimiter)
        {
            var cells = new List<string>();
            var sb = new StringBuilder();
            var inQuotes = false;
            foreach (var c in line)
            {
                if (c == '"') { inQuotes = !inQuotes; continue; }
                if (c == delimiter && !inQuotes) { cells.Add(sb.ToString()); sb.Clear(); continue; }
                sb.Append(c);
            }
            cells.Add(sb.ToString());
            return cells.Select(x => x.Trim()).ToArray();
        }

        private static string? Cell(string[] cells, int index) =>
            index >= 0 && index < cells.Length ? cells[index] : null;

        private static string? Trunc(string? s, int max) =>
            string.IsNullOrWhiteSpace(s) ? null : (s.Trim().Length > max ? s.Trim()[..max] : s.Trim());

        private static bool TryParseBankDate(string? raw, out DateTime date)
        {
            date = default;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            var s = raw.Trim();
            string[] formats =
            {
                "dd/MM/yyyy", "dd-MM-yyyy", "dd.MM.yyyy", "yyyy-MM-dd",
                "dd/MM/yyyy HH:mm", "dd/MM/yyyy HH:mm:ss", "yyyy-MM-dd HH:mm:ss",
                "ddMMyyyy", "ddMMyyyy HHmm"
            };
            if (DateTime.TryParseExact(s, formats, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out date)) return true;
            return DateTime.TryParse(s, CultureInfo.GetCultureInfo("vi-VN"),
                DateTimeStyles.None, out date);
        }

        private static bool TryParseAmount(string? raw, out decimal amount)
        {
            amount = 0;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            var s = raw.Trim()
                .Replace("đ", "").Replace("Đ", "").Replace("VND", "")
                .Replace(" ", "");
            var neg = s.StartsWith('-');
            if (neg) s = s[1..];
            // VND nguyên — bỏ mọi dấu phân tách nghìn.
            var digits = new string(s.Where(char.IsDigit).ToArray());
            if (digits.Length == 0 || digits.Length > 15) return false;
            if (!long.TryParse(digits, out var v)) return false;
            amount = neg ? -v : v;
            return true;
        }

        // ================= NHẬP SAO KÊ =================

        public PartnerBankImportResult ImportStatement(string csvContent, string accountIdentifier,
            string fileName, int actorId, string? requestKey)
        {
            var parsed = ParseStatement(csvContent);
            if (!parsed.Success)
                return PartnerBankImportResultFail(parsed.Message);
            return ImportRows(parsed.Rows, accountIdentifier, fileName, actorId, requestKey);
        }

        public PartnerBankImportResult ImportRows(List<PartnerBankStatementRow> rows,
            string accountIdentifier, string fileName, int actorId, string? requestKey)
        {
            var account = (accountIdentifier ?? "").Trim();
            if (account.Length == 0) return PartnerBankImportResultFail("Thiếu tài khoản ngân hàng nhận.");
            if (actorId <= 0) return PartnerBankImportResultFail("Không xác định được người thực hiện.");
            if (rows == null || rows.Count == 0) return PartnerBankImportResultFail("Không có dòng dữ liệu.");
            if (rows.Count > MaxImportRows) return PartnerBankImportResultFail($"Vượt quá {MaxImportRows} dòng.");

            var key = string.IsNullOrWhiteSpace(requestKey) ? $"bimp-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerBankImport", account,
                string.Join(",", rows.Select(r => $"{r.RowNumber}:{r.Date:yyyyMMdd}:{r.Amount}:{r.Direction}")));
            var replay = TryReplayRequest(key, "PartnerBankImport", fingerprint, 0, actorId);
            if (replay != null)
                return new PartnerBankImportResult
                {
                    Success = replay.Success, Message = replay.Message, BatchId = replay.EntityId
                };

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerBankImport", fingerprint, 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    var again = TryReplayRequest(key, "PartnerBankImport", fingerprint, 0, actorId);
                    return again == null
                        ? PartnerBankImportResultFail("Yêu cầu đang được xử lý, vui lòng thử lại.")
                        : new PartnerBankImportResult { Success = again.Success, Message = again.Message, BatchId = again.EntityId };
                }

                // Fingerprint các dòng hợp lệ; dòng lỗi chỉ đếm, không insert.
                var validRows = rows.Where(r => r.Error == null).ToList();
                var fingerprints = validRows.Select(r => ComputeFingerprint(account, r)).ToList();

                // Chống trùng: DB + trùng trong cùng file.
                var existing = _context.PartnerBankTransactions.AsNoTracking()
                    .Where(t => t.AccountIdentifier == account && fingerprints.Contains(t.Fingerprint))
                    .Select(t => t.Fingerprint).ToList().ToHashSet();
                var seen = new HashSet<string>();
                var toInsert = new List<(PartnerBankStatementRow Row, string Fingerprint)>();
                var dupCount = 0;
                for (var i = 0; i < validRows.Count; i++)
                {
                    var fp = fingerprints[i];
                    if (existing.Contains(fp) || !seen.Add(fp)) { dupCount++; continue; }
                    toInsert.Add((validRows[i], fp));
                }

                var batch = new PartnerBankImportBatch
                {
                    FileName = Trunc(fileName, 260) ?? "import.csv",
                    AccountIdentifier = account,
                    TotalRows = rows.Count,
                    ImportedBy = actorId,
                    CreatedTime = DateTime.Now
                };
                _context.PartnerBankImportBatches.Add(batch);
                _context.SaveChanges();

                var errors = rows.Where(r => r.Error != null)
                    .Select(r => $"Dòng {r.RowNumber}: {r.Error}").ToList();
                var errorCount = rows.Count - validRows.Count;

                foreach (var (row, fp) in toInsert)
                {
                    var txn = new PartnerBankTransaction
                    {
                        ImportBatchId = batch.Id,
                        AccountIdentifier = account,
                        BankReference = row.Reference,
                        TransactionDate = row.Date,
                        Amount = row.Amount,
                        Direction = row.Direction,
                        Description = row.Description,
                        Counterparty = row.Counterparty,
                        Fingerprint = fp,
                        Status = row.Direction == PartnerBankTxnDirections.Credit
                            ? PartnerBankTxnStatuses.Imported
                            : PartnerBankTxnStatuses.Invalid,
                        RejectionReason = row.Direction == PartnerBankTxnDirections.Debit
                            ? "Giao dịch tiền ra — không dùng để ghi nhận phiếu thu."
                            : null,
                        CreatedTime = DateTime.Now
                    };
                    _context.PartnerBankTransactions.Add(txn);
                }
                try
                {
                    _context.SaveChanges();
                }
                catch (DbUpdateException)
                {
                    // Race: import khác cùng fingerprint — rollback, đánh dấu dup phần xung đột.
                    SafeRollback(tx);
                    _context.ChangeTracker.Clear();
                    return ImportRowsRowByRow(rows, account, Trunc(fileName, 260) ?? "import.csv",
                        actorId, key, fingerprint);
                }

                // Gợi ý ghép cho các giao dịch tiền vào vừa import.
                foreach (var t in _context.PartnerBankTransactions.Local
                             .Where(t => t.ImportBatchId == batch.Id && t.Direction == PartnerBankTxnDirections.Credit))
                    ApplySuggestion(t);
                _context.SaveChanges();

                var imported = _context.PartnerBankTransactions.Local
                    .Count(t => t.ImportBatchId == batch.Id);
                batch.ImportedCount = imported;
                batch.DuplicateCount = dupCount;
                batch.ErrorCount = errorCount;
                _context.PartnerAuditLogs.Add(Audit(null, actorId, "Partner.Bank.Import",
                    "PartnerBankImportBatch", batch.Id, null,
                    JsonSerializer.Serialize(new
                    {
                        batch.FileName, batch.AccountIdentifier,
                        batch.TotalRows, imported, dupCount, errorCount
                    })));
                CompleteRequest(req, batch.Id);
                _context.SaveChanges();
                tx.Commit();

                var result = new PartnerBankImportResult
                {
                    Success = true,
                    Message = $"Đã import {imported} giao dịch " +
                        $"({dupCount} trùng, {errorCount} lỗi).",
                    BatchId = batch.Id,
                    TotalRows = rows.Count,
                    ImportedCount = imported,
                    DuplicateCount = dupCount,
                    ErrorCount = errorCount,
                    Errors = errors.Take(50).ToList()
                };
                return result;
            }
            catch
            {
                SafeRollback(tx);
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        /// <summary>Rollback khi server có thể đã tự hủy transaction — không để lỗi phụ che lỗi gốc.</summary>
        private static void SafeRollback(IDbContextTransaction tx)
        {
            try { tx.Rollback(); }
            catch (InvalidOperationException) { /* transaction đã kết thúc ở server */ }
        }

        /// <summary>Fallback khi index duy nhất bắt race — insert từng dòng, đếm dup/lỗi.</summary>
        private PartnerBankImportResult ImportRowsRowByRow(List<PartnerBankStatementRow> rows,
            string account, string fileName, int actorId, string requestKey, string fingerprint)
        {
            // Request gốc đã rollback cùng transaction — tạo request mới cho lần chạy lại.
            var key = Trunc($"{requestKey}-r{Guid.NewGuid():N}", 100) ?? requestKey;
            var fp2 = Fingerprint("PartnerBankImportRetry", fingerprint);
            var replay = TryReplayRequest(key, "PartnerBankImport", fp2, 0, actorId);
            if (replay != null)
                return new PartnerBankImportResult { Success = replay.Success, Message = replay.Message };

            var result = new PartnerBankImportResult { Success = true };
            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerBankImport", fp2, 0, actorId);
                var batch = new PartnerBankImportBatch
                {
                    FileName = fileName, AccountIdentifier = account,
                    TotalRows = rows.Count, ImportedBy = actorId, CreatedTime = DateTime.Now
                };
                _context.PartnerBankImportBatches.Add(batch);
                _context.SaveChanges();

                var errors = new List<string>();
                foreach (var row in rows)
                {
                    if (row.Error != null)
                    {
                        result.ErrorCount++;
                        errors.Add($"Dòng {row.RowNumber}: {row.Error}");
                        continue;
                    }
                    var fp = ComputeFingerprint(account, row);
                    var dup = _context.PartnerBankTransactions.AsNoTracking()
                        .Any(t => t.AccountIdentifier == account && t.Fingerprint == fp);
                    if (dup) { result.DuplicateCount++; continue; }
                    var txn = new PartnerBankTransaction
                    {
                        ImportBatchId = batch.Id, AccountIdentifier = account,
                        BankReference = row.Reference, TransactionDate = row.Date,
                        Amount = row.Amount, Direction = row.Direction,
                        Description = row.Description, Counterparty = row.Counterparty,
                        Fingerprint = fp,
                        Status = row.Direction == PartnerBankTxnDirections.Credit
                            ? PartnerBankTxnStatuses.Imported : PartnerBankTxnStatuses.Invalid,
                        RejectionReason = row.Direction == PartnerBankTxnDirections.Debit
                            ? "Giao dịch tiền ra — không dùng để ghi nhận phiếu thu." : null,
                        CreatedTime = DateTime.Now
                    };
                    _context.PartnerBankTransactions.Add(txn);
                    try { _context.SaveChanges(); }
                    catch (DbUpdateException)
                    {
                        _context.Entry(txn).State = EntityState.Detached;
                        result.DuplicateCount++;
                    }
                }

                foreach (var t in _context.PartnerBankTransactions.Local
                             .Where(t => t.ImportBatchId == batch.Id && t.Direction == PartnerBankTxnDirections.Credit))
                    ApplySuggestion(t);
                _context.SaveChanges();

                batch.ImportedCount = _context.PartnerBankTransactions.Local.Count(t => t.ImportBatchId == batch.Id);
                batch.DuplicateCount = result.DuplicateCount;
                batch.ErrorCount = result.ErrorCount;
                result.BatchId = batch.Id;
                result.TotalRows = rows.Count;
                result.ImportedCount = batch.ImportedCount;
                result.Errors = errors.Take(50).ToList();
                result.Message = $"Đã import {result.ImportedCount} giao dịch " +
                    $"({result.DuplicateCount} trùng, {result.ErrorCount} lỗi).";
                if (req != null) { CompleteRequest(req, batch.Id); _context.SaveChanges(); }
                tx.Commit();
                return result;
            }
            catch
            {
                SafeRollback(tx);
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        private static PartnerBankImportResult PartnerBankImportResultFail(string msg) =>
            new() { Success = false, Message = msg };

        // ---------- Fingerprint ----------

        internal static string ComputeFingerprint(string account, PartnerBankStatementRow row)
        {
            var desc = NormalizeText(row.Description);
            var raw = string.Join("|", account.Trim().ToUpperInvariant(),
                (row.Reference ?? "").Trim().ToUpperInvariant(),
                row.Date.ToString("yyyyMMdd"), row.Amount.ToString("0.##"), desc);
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
        }

        private static string NormalizeText(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            var sb = new StringBuilder();
            var lastSpace = true;
            foreach (var c in s.Trim().ToUpperInvariant())
            {
                if (char.IsWhiteSpace(c)) { if (!lastSpace) sb.Append(' '); lastSpace = true; }
                else { sb.Append(c); lastSpace = false; }
            }
            return sb.ToString();
        }

        // ================= GỢI Ý GHÉP =================

        /// <summary>
        /// Gợi ý theo thứ tự: ReferenceNo/PaymentCode → PartnerCode → PartnerName → Amount+time.
        /// Chỉ gợi ý — không bao giờ tự xác nhận.
        /// </summary>
        private void ApplySuggestion(PartnerBankTransaction txn)
        {
            var desc = NormalizeText(txn.Description);
            if (desc.Length == 0)
            {
                txn.Status = PartnerBankTxnStatuses.Imported;
                txn.MatchReason = "Nội dung trống — không đủ thông tin gợi ý.";
                return;
            }

            // 1) ReferenceNo / PaymentCode trong nội dung
            var all = _context.PartnerPayments.AsNoTracking()
                .Where(p => !p.IsDeleted)
                .Select(p => new { p.Id, p.PaymentCode, p.ReferenceNo, p.Status, p.PartnerId })
                .ToList();

            var refHit = all.FirstOrDefault(p =>
                !string.IsNullOrWhiteSpace(p.ReferenceNo) && p.ReferenceNo!.Length >= 4
                && desc.Contains(NormalizeText(p.ReferenceNo)));
            if (refHit == null)
                refHit = all.FirstOrDefault(p =>
                    p.PaymentCode.Length >= 6 && desc.Contains(NormalizeText(p.PaymentCode)));
            if (refHit != null)
            {
                txn.SuggestedPaymentId = refHit.Id;
                txn.SuggestedPartnerId = refHit.PartnerId;
                txn.MatchMethod = PartnerBankMatchMethods.Reference;
                txn.MatchReason = refHit.Status == PartnerReceiptStatuses.Pending
                    ? $"Khớp mã tham chiếu {refHit.ReferenceNo ?? refHit.PaymentCode} — phiếu thu Pending."
                    : $"Khớp mã {refHit.ReferenceNo ?? refHit.PaymentCode} nhưng phiếu thu đã {StatusText(refHit.Status)} — kiểm tra trùng.";
                txn.Status = PartnerBankTxnStatuses.Suggested;
                return;
            }

            // 2) PartnerCode trong nội dung
            var partners = _context.Partners.AsNoTracking()
                .Where(p => !p.IsDeleted && p.PartnerCode != null && p.PartnerCode.Length >= 3)
                .Select(p => new { p.Id, p.PartnerCode, p.CompanyName }).ToList();
            var codeHit = partners.FirstOrDefault(p =>
                p.PartnerCode.Length >= 3 && desc.Contains(NormalizeText(p.PartnerCode)));
            if (codeHit != null)
            {
                txn.SuggestedPartnerId = codeHit.Id;
                txn.MatchMethod = PartnerBankMatchMethods.PartnerCode;
                txn.MatchReason = $"Khớp mã đối tác {codeHit.PartnerCode}.";
                TrySuggestPaymentForPartner(txn, codeHit.Id, PartnerBankMatchMethods.PartnerCode);
                return;
            }

            // 3) Tên Partner trong nội dung
            var nameHit = partners.FirstOrDefault(p =>
                !string.IsNullOrWhiteSpace(p.CompanyName) && p.CompanyName.Trim().Length >= 4
                && desc.Contains(NormalizeText(p.CompanyName)));
            if (nameHit != null)
            {
                txn.SuggestedPartnerId = nameHit.Id;
                txn.MatchMethod = PartnerBankMatchMethods.PartnerName;
                txn.MatchReason = $"Khớp tên đối tác '{nameHit.CompanyName}'.";
                TrySuggestPaymentForPartner(txn, nameHit.Id, PartnerBankMatchMethods.PartnerName);
                return;
            }

            // 4) Số tiền + thời gian gần với phiếu thu Pending
            var pending = _context.PartnerPayments.AsNoTracking()
                .Where(p => !p.IsDeleted && p.Status == PartnerReceiptStatuses.Pending)
                .Select(p => new { p.Id, p.PartnerId, p.Amount, p.PaidAt, p.PaymentCode })
                .ToList();
            var amountHits = pending.Where(p => p.Amount == txn.Amount
                && Math.Abs((p.PaidAt - txn.TransactionDate).TotalDays) <= 7).ToList();
            if (amountHits.Count == 1)
            {
                var hit = amountHits[0];
                txn.SuggestedPartnerId = hit.PartnerId;
                txn.SuggestedPaymentId = hit.Id;
                txn.MatchMethod = PartnerBankMatchMethods.AmountTime;
                txn.MatchReason = $"Duy nhất một phiếu thu Pending {hit.PaymentCode} cùng số tiền trong ±7 ngày — cần kiểm tra thủ công.";
                txn.Status = PartnerBankTxnStatuses.Suggested;
                return;
            }
            if (amountHits.Count > 1)
            {
                txn.MatchMethod = PartnerBankMatchMethods.AmountTime;
                txn.MatchReason = $"Có {amountHits.Count} phiếu thu Pending cùng số tiền ±7 ngày — nhiều ứng viên.";
                txn.Status = PartnerBankTxnStatuses.Suggested;
                return;
            }

            txn.Status = PartnerBankTxnStatuses.Imported;
            txn.MatchReason = "Không tìm thấy đối tác/phiếu thu phù hợp.";
        }

        private void TrySuggestPaymentForPartner(PartnerBankTransaction txn, int partnerId, string method)
        {
            var hits = _context.PartnerPayments.AsNoTracking()
                .Where(p => !p.IsDeleted && p.PartnerId == partnerId
                    && p.Status == PartnerReceiptStatuses.Pending && p.Amount == txn.Amount)
                .Select(p => new { p.Id, p.PaymentCode }).ToList();
            if (hits.Count == 1)
            {
                txn.SuggestedPaymentId = hits[0].Id;
                txn.MatchReason += $" Phiếu thu Pending {hits[0].PaymentCode} trùng số tiền.";
            }
            else if (hits.Count > 1)
                txn.MatchReason += $" Có {hits.Count} phiếu thu Pending cùng số tiền — cần chọn thủ công.";
            else
                txn.MatchReason += " Không có phiếu thu Pending trùng số tiền.";
            txn.Status = PartnerBankTxnStatuses.Suggested;
        }

        private static string StatusText(int status) => status switch
        {
            PartnerReceiptStatuses.Pending => "chờ xác nhận",
            PartnerReceiptStatuses.Confirmed => "đã xác nhận",
            PartnerReceiptStatuses.Rejected => "đã từ chối",
            PartnerReceiptStatuses.Voided => "đã hủy",
            _ => "không rõ"
        };

        // ================= TRUY VẤN =================

        public List<PartnerBankTransactionItem> ListTransactions(int? status = null,
            DateTime? from = null, DateTime? to = null, string? account = null, int? partnerId = null)
        {
            var q = _context.PartnerBankTransactions.AsNoTracking()
                .Include(t => t.ImportBatch)
                .Include(t => t.Partner)
                .Include(t => t.PartnerPayment)
                .AsQueryable();
            if (status.HasValue) q = q.Where(t => t.Status == status.Value);
            if (from.HasValue) q = q.Where(t => t.TransactionDate >= from.Value.Date);
            if (to.HasValue) q = q.Where(t => t.TransactionDate < to.Value.Date.AddDays(1));
            if (!string.IsNullOrWhiteSpace(account))
                q = q.Where(t => t.AccountIdentifier == account.Trim());
            if (partnerId is > 0) q = q.Where(t => t.PartnerId == partnerId || t.SuggestedPartnerId == partnerId);
            return q.OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.Id)
                .Take(500).ToList()
                .Select(ToItem).ToList();
        }

        public PartnerBankTransactionDetail? GetTransactionDetail(int id)
        {
            var t = _context.PartnerBankTransactions.AsNoTracking()
                .Include(x => x.ImportBatch)
                .Include(x => x.Partner)
                .Include(x => x.PartnerPayment)
                .FirstOrDefault(x => x.Id == id && !x.IsDeleted);
            if (t == null) return null;

            var partnerId = t.PartnerId ?? t.SuggestedPartnerId;
            var pending = partnerId is > 0
                ? _context.PartnerPayments.AsNoTracking()
                    .Where(p => !p.IsDeleted && p.PartnerId == partnerId && p.Status == PartnerReceiptStatuses.Pending)
                    .OrderByDescending(p => p.Id).Take(50).ToList()
                    .Select(p => new PartnerBankPaymentOption
                    {
                        PaymentId = p.Id, PaymentCode = p.PaymentCode, Amount = p.Amount,
                        PaidAt = p.PaidAt, ReferenceNo = p.ReferenceNo
                    }).ToList()
                : new List<PartnerBankPaymentOption>();

            return new PartnerBankTransactionDetail
            {
                Item = ToItem(t),
                SuggestedPartnerId = t.SuggestedPartnerId,
                SuggestedPartnerName = t.SuggestedPartnerId is > 0
                    ? _context.Partners.AsNoTracking().Where(p => p.Id == t.SuggestedPartnerId)
                        .Select(p => p.CompanyName).FirstOrDefault() : null,
                SuggestedPaymentId = t.SuggestedPaymentId,
                SuggestedPaymentCode = t.SuggestedPaymentId is > 0
                    ? _context.PartnerPayments.AsNoTracking().Where(p => p.Id == t.SuggestedPaymentId)
                        .Select(p => p.PaymentCode).FirstOrDefault() : null,
                LinkedPaymentStatus = t.PartnerPayment?.Status,
                PendingPayments = pending
            };
        }

        public List<PartnerBankCandidate> SearchCandidates(int transactionId, string? term)
        {
            var txn = _context.PartnerBankTransactions.AsNoTracking()
                .FirstOrDefault(t => t.Id == transactionId && !t.IsDeleted);
            if (txn == null || txn.Status is PartnerBankTxnStatuses.Confirmed or PartnerBankTxnStatuses.Rejected)
                return new List<PartnerBankCandidate>();

            var termText = (term ?? "").Trim();
            var result = new List<PartnerBankCandidate>();
            if (termText.Length == 0) return result;

            // Partner theo code/tên
            var partners = _context.Partners.AsNoTracking()
                .Where(p => !p.IsDeleted &&
                    (p.PartnerCode.Contains(termText) || p.CompanyName.Contains(termText)))
                .OrderBy(p => p.Id).Take(20).ToList();
            foreach (var p in partners)
            {
                var pending = _context.PartnerPayments.AsNoTracking()
                    .Where(x => !x.IsDeleted && x.PartnerId == p.Id
                        && x.Status == PartnerReceiptStatuses.Pending)
                    .OrderByDescending(x => x.Id).Take(5).ToList();
                if (pending.Count == 0)
                {
                    result.Add(new PartnerBankCandidate
                    {
                        PartnerId = p.Id, PartnerCode = p.PartnerCode,
                        CompanyName = p.CompanyName, Reason = "Không có phiếu thu Pending"
                    });
                }
                foreach (var pay in pending)
                {
                    result.Add(new PartnerBankCandidate
                    {
                        PartnerId = p.Id, PartnerCode = p.PartnerCode, CompanyName = p.CompanyName,
                        PaymentId = pay.Id, PaymentCode = pay.PaymentCode, PaymentAmount = pay.Amount,
                        Reason = pay.Amount == txn.Amount ? "Số tiền trùng giao dịch" : ""
                    });
                }
            }

            // Phiếu thu theo PaymentCode/ReferenceNo trực tiếp
            var pays = _context.PartnerPayments.AsNoTracking()
                .Where(p => !p.IsDeleted && p.Status == PartnerReceiptStatuses.Pending &&
                    (p.PaymentCode.Contains(termText) || (p.ReferenceNo != null && p.ReferenceNo.Contains(termText))))
                .OrderByDescending(p => p.Id).Take(20).ToList();
            foreach (var pay in pays)
            {
                var p = partners.FirstOrDefault(x => x.Id == pay.PartnerId)
                    ?? _context.Partners.AsNoTracking().FirstOrDefault(x => x.Id == pay.PartnerId);
                if (p == null) continue;
                if (result.Any(r => r.PaymentId == pay.Id)) continue;
                result.Add(new PartnerBankCandidate
                {
                    PartnerId = p.Id, PartnerCode = p.PartnerCode, CompanyName = p.CompanyName,
                    PaymentId = pay.Id, PaymentCode = pay.PaymentCode, PaymentAmount = pay.Amount,
                    Reason = "Khớp mã phiếu thu/tham chiếu"
                });
            }
            return result;
        }

        public List<PartnerAuditLog> GetTransactionAudit(int transactionId) =>
            _context.PartnerAuditLogs.AsNoTracking()
                .Where(a => a.EntityType == "PartnerBankTransaction" && a.EntityId == transactionId)
                .OrderByDescending(a => a.Id).Take(100).ToList();

        private static PartnerBankTransactionItem ToItem(PartnerBankTransaction t) => new()
        {
            Id = t.Id, ImportBatchId = t.ImportBatchId,
            FileName = t.ImportBatch?.FileName,
            AccountIdentifier = t.AccountIdentifier,
            BankReference = t.BankReference, TransactionDate = t.TransactionDate,
            Amount = t.Amount, Direction = t.Direction,
            Description = t.Description, Counterparty = t.Counterparty,
            Status = t.Status,
            PartnerName = t.Partner?.CompanyName,
            PaymentCode = t.PartnerPayment?.PaymentCode,
            MatchMethod = t.MatchMethod, MatchReason = t.MatchReason,
            RejectionReason = t.RejectionReason
        };

        // ================= GHÉP / TẠO PHIẾU THU =================

        public PartnerFinanceResult LinkToPayment(int transactionId, int paymentId,
            int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"blink-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerBankLink", transactionId, paymentId);
            var txnPartner = _context.PartnerBankTransactions.AsNoTracking()
                .Where(t => t.Id == transactionId).Select(t => (int?)t.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerBankLink", fingerprint, txnPartner ?? 0, actorId);
            if (replay != null) return replay;

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerBankLink", fingerprint, txnPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerBankLink", fingerprint, txnPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                }

                var paymentPartner = _context.PartnerPayments.AsNoTracking()
                    .Where(p => p.Id == paymentId && !p.IsDeleted)
                    .Select(p => (int?)p.PartnerId).FirstOrDefault();
                if (paymentPartner == null) return PartnerFinanceResult.Fail("Không tìm thấy phiếu thu.");

                // Canonical lock: Partner (của phiếu thu) → Transaction → Payment
                LockPartner(paymentPartner.Value);
                var txn = LockBankTransaction(transactionId);
                if (txn == null) return PartnerFinanceResult.Fail("Không tìm thấy giao dịch ngân hàng.");
                if (txn.Direction != PartnerBankTxnDirections.Credit)
                    return PartnerFinanceResult.Fail("Chỉ ghép được giao dịch tiền vào.");
                if (txn.Status is not (PartnerBankTxnStatuses.Imported or PartnerBankTxnStatuses.Suggested))
                    return PartnerFinanceResult.Fail("Giao dịch không ở trạng thái cho phép ghép.");

                var payment = _context.PartnerPayments
                    .FromSqlRaw("SELECT * FROM PartnerPayments WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", paymentId)
                    .FirstOrDefault();
                if (payment == null) return PartnerFinanceResult.Fail("Không tìm thấy phiếu thu.");
                if (payment.Status != PartnerReceiptStatuses.Pending)
                    return PartnerFinanceResult.Fail("Chỉ ghép được với phiếu thu đang chờ xác nhận.");
                if (payment.Amount != txn.Amount)
                    return PartnerFinanceResult.Fail(
                        $"Số tiền phiếu thu ({payment.Amount.ToString("N0", VndCulture)}đ) khác giao dịch ({txn.Amount.ToString("N0", VndCulture)}đ) — từ chối ghép.");

                // Một phiếu thu chỉ gắn một giao dịch ngân hàng.
                var alreadyLinked = _context.PartnerBankTransactions.AsNoTracking()
                    .Any(t => t.PartnerPaymentId == paymentId
                        && t.Status != PartnerBankTxnStatuses.Rejected
                        && t.Id != transactionId);
                if (alreadyLinked)
                    return PartnerFinanceResult.Fail("Phiếu thu này đã được ghép với giao dịch ngân hàng khác.");

                var before = JsonSerializer.Serialize(new { txn.Status, txn.PartnerPaymentId });
                txn.PartnerId = payment.PartnerId;
                txn.PartnerPaymentId = paymentId;
                txn.MatchMethod = PartnerBankMatchMethods.Manual;
                txn.MatchReason = "Nhân viên chọn ghép thủ công.";
                txn.Status = PartnerBankTxnStatuses.Matched;
                txn.MatchedBy = actorId;
                txn.MatchedAt = DateTime.Now;
                txn.UpdatedTime = DateTime.Now;
                _context.PartnerAuditLogs.Add(Audit(payment.PartnerId, actorId,
                    "Partner.Bank.Match", "PartnerBankTransaction", txn.Id, before,
                    JsonSerializer.Serialize(new { txn.PartnerId, txn.PartnerPaymentId, txn.Amount })));
                CompleteRequest(req, txn.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok($"Đã ghép giao dịch với phiếu thu {payment.PaymentCode}.", txn.Id);
            }
            catch
            {
                SafeRollback(tx);
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        public PartnerFinanceResult CreatePaymentAndLink(int transactionId, int partnerId,
            int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"bcr-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerBankCreatePayment", transactionId, partnerId);
            var replay = TryReplayRequest(key, "PartnerBankCreatePayment", fingerprint, partnerId, actorId);
            if (replay != null) return replay;

            var txn = _context.PartnerBankTransactions.AsNoTracking()
                .FirstOrDefault(t => t.Id == transactionId && !t.IsDeleted);
            if (txn == null) return PartnerFinanceResult.Fail("Không tìm thấy giao dịch ngân hàng.");
            if (txn.Direction != PartnerBankTxnDirections.Credit)
                return PartnerFinanceResult.Fail("Chỉ tạo phiếu thu từ giao dịch tiền vào.");
            if (txn.Status is not (PartnerBankTxnStatuses.Imported or PartnerBankTxnStatuses.Suggested))
                return PartnerFinanceResult.Fail("Giao dịch không ở trạng thái cho phép tạo phiếu thu.");

            // Bước 1: tạo PartnerPayment Pending qua service hiện có (transaction riêng).
            var note = $"Giao dịch NH {txn.AccountIdentifier} ngày {txn.TransactionDate:dd/MM/yyyy}" +
                (txn.BankReference == null ? "" : $" ref {txn.BankReference}");
            var created = _finance.CreateReceipt(partnerId, txn.Amount,
                PartnerPaymentMethods.BankTransfer, txn.TransactionDate,
                txn.BankReference ?? Trunc(txn.Description, 90), note, actorId, $"{key}-rcpt");
            if (!created.Success || created.EntityId <= 0)
                return PartnerFinanceResult.Fail($"Không tạo được phiếu thu: {created.Message}");

            // Bước 2: ghép trong transaction riêng; thất bại → hủy phiếu thu vừa tạo.
            var link = LinkToPayment(transactionId, created.EntityId, actorId, $"{key}-link");
            if (!link.Success)
            {
                _finance.VoidReceipt(created.EntityId,
                    $"Tạo nhầm do giao dịch ngân hàng không ghép được: {link.Message}",
                    actorId, $"{key}-void");
                return PartnerFinanceResult.Fail($"Đã hủy phiếu thu vừa tạo. {link.Message}");
            }
            return PartnerFinanceResult.Ok(
                $"Đã tạo phiếu thu Pending và ghép giao dịch ngân hàng.", created.EntityId);
        }

        public PartnerFinanceResult ConfirmTransaction(int transactionId, int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"bcon-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerBankConfirm", transactionId);
            var txnPartner = _context.PartnerBankTransactions.AsNoTracking()
                .Where(t => t.Id == transactionId).Select(t => (int?)t.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerBankConfirm", fingerprint, txnPartner ?? 0, actorId);
            if (replay != null) return replay;

            var txnPeek = _context.PartnerBankTransactions.AsNoTracking()
                .FirstOrDefault(t => t.Id == transactionId && !t.IsDeleted);
            if (txnPeek == null) return PartnerFinanceResult.Fail("Không tìm thấy giao dịch ngân hàng.");
            if (txnPeek.Status == PartnerBankTxnStatuses.Confirmed)
                return PartnerFinanceResult.Fail("Giao dịch đã được xác nhận trước đó.");
            if (txnPeek.Status != PartnerBankTxnStatuses.Matched || txnPeek.PartnerPaymentId == null)
                return PartnerFinanceResult.Fail("Chỉ xác nhận được giao dịch đã ghép phiếu thu.");

            // Xác nhận phiếu thu qua luồng Phase 4 hiện có (idempotent, transaction riêng).
            // notifyPartner=false: email BankConfirmed bên dưới đã bao gồm sự kiện này — tránh email kép.
            var confirm = _finance.ConfirmReceipt(txnPeek.PartnerPaymentId.Value, actorId,
                $"{key}-rcptcf", notifyPartner: false);
            if (!confirm.Success)
                return PartnerFinanceResult.Fail($"Xác nhận phiếu thu thất bại: {confirm.Message}");

            // Đánh dấu giao dịch Confirmed — an toàn khi retry (payment đã Confirmed vẫn Ok).
            using var tx = _context.Database.BeginTransaction();
            try
            {
                var req = BeginRequest(key, "PartnerBankConfirm", fingerprint, txnPartner ?? 0, actorId);
                if (req == null)
                {
                    tx.Commit();
                    return TryReplayRequest(key, "PartnerBankConfirm", fingerprint, txnPartner ?? 0, actorId)
                        ?? PartnerFinanceResult.Ok("Yêu cầu đã được xử lý.", transactionId);
                }

                var txn = LockBankTransaction(transactionId);
                if (txn == null) return PartnerFinanceResult.Fail("Không tìm thấy giao dịch ngân hàng.");
                if (txn.Status == PartnerBankTxnStatuses.Confirmed)
                    return PartnerFinanceResult.Fail("Giao dịch đã được xác nhận bởi thao tác khác.");
                if (txn.Status != PartnerBankTxnStatuses.Matched)
                    return PartnerFinanceResult.Fail("Trạng thái giao dịch đã thay đổi, vui lòng tải lại.");

                var payStatus = _context.PartnerPayments.AsNoTracking()
                    .Where(p => p.Id == txn.PartnerPaymentId).Select(p => (int?)p.Status).FirstOrDefault();
                if (payStatus != PartnerReceiptStatuses.Confirmed)
                    return PartnerFinanceResult.Fail("Phiếu thu liên kết chưa ở trạng thái đã xác nhận.");

                txn.Status = PartnerBankTxnStatuses.Confirmed;
                txn.ConfirmedBy = actorId;
                txn.ConfirmedAt = DateTime.Now;
                txn.UpdatedTime = DateTime.Now;
                _context.PartnerAuditLogs.Add(Audit(txn.PartnerId, actorId,
                    "Partner.Bank.Confirm", "PartnerBankTransaction", txn.Id, null,
                    JsonSerializer.Serialize(new { txn.Id, txn.PartnerPaymentId, txn.Amount })));
                if (txn.PartnerId is > 0)
                    _email?.Enqueue(PartnerEmailEventTypes.BankConfirmed, "PartnerBankTransaction", txn.Id,
                        txn.PartnerId.Value, new PartnerEmailPayload(
                            txn.BankReference ?? $"GD-{txn.Id}", txn.Amount, DateTime.Now,
                            "Đã đối soát", null, $"/PartnerBank/TransactionDetail/{txn.Id}"));
                CompleteRequest(req, txn.Id);
                _context.SaveChanges();
                tx.Commit();
                return PartnerFinanceResult.Ok("Đã xác nhận giao dịch ngân hàng.", txn.Id);
            }
            catch
            {
                SafeRollback(tx);
                _context.ChangeTracker.Clear();
                throw;
            }
        }

        public PartnerFinanceResult RejectTransaction(int transactionId, string reason,
            int actorId, string? requestKey)
        {
            if (actorId <= 0) return PartnerFinanceResult.Fail("Không xác định được người thực hiện.");
            if (string.IsNullOrWhiteSpace(reason)) return PartnerFinanceResult.Fail("Từ chối bắt buộc có lý do.");
            var key = string.IsNullOrWhiteSpace(requestKey) ? $"brej-{Guid.NewGuid():N}" : requestKey.Trim();
            var fingerprint = Fingerprint("PartnerBankReject", transactionId, reason);
            var txnPartner = _context.PartnerBankTransactions.AsNoTracking()
                .Where(t => t.Id == transactionId).Select(t => (int?)t.PartnerId).FirstOrDefault();
            var replay = TryReplayRequest(key, "PartnerBankReject", fingerprint, txnPartner ?? 0, actorId);
            if (replay != null) return replay;

            int? pendingPaymentToReject = null;
            string? paymentCode = null;
            using (var tx = _context.Database.BeginTransaction())
            {
                try
                {
                    var req = BeginRequest(key, "PartnerBankReject", fingerprint, txnPartner ?? 0, actorId);
                    if (req == null)
                    {
                        tx.Commit();
                        return TryReplayRequest(key, "PartnerBankReject", fingerprint, txnPartner ?? 0, actorId)
                            ?? PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
                    }

                    var txn = LockBankTransaction(transactionId);
                    if (txn == null) return PartnerFinanceResult.Fail("Không tìm thấy giao dịch ngân hàng.");
                    if (txn.Status is PartnerBankTxnStatuses.Confirmed or PartnerBankTxnStatuses.Rejected)
                        return PartnerFinanceResult.Fail("Giao dịch không thể từ chối ở trạng thái hiện tại.");

                    // Phiếu thu đã Confirmed → không được từ chối giao dịch (tiền đã ghi sổ).
                    if (txn.PartnerPaymentId is > 0)
                    {
                        var payStatus = _context.PartnerPayments.AsNoTracking()
                            .Where(p => p.Id == txn.PartnerPaymentId).Select(p => (int?)p.Status).FirstOrDefault();
                        if (payStatus == PartnerReceiptStatuses.Confirmed)
                            return PartnerFinanceResult.Fail("Phiếu thu liên kết đã xác nhận — không thể từ chối giao dịch.");
                        if (payStatus == PartnerReceiptStatuses.Pending)
                        {
                            pendingPaymentToReject = txn.PartnerPaymentId;
                            paymentCode = _context.PartnerPayments.AsNoTracking()
                                .Where(p => p.Id == txn.PartnerPaymentId).Select(p => p.PaymentCode).FirstOrDefault();
                        }
                    }

                    txn.Status = PartnerBankTxnStatuses.Rejected;
                    txn.RejectionReason = reason.Trim();
                    txn.UpdatedTime = DateTime.Now;
                    _context.PartnerAuditLogs.Add(Audit(txn.PartnerId, actorId,
                        "Partner.Bank.Reject", "PartnerBankTransaction", txn.Id, null,
                        JsonSerializer.Serialize(new { txn.Id, txn.Amount }), reason.Trim()));
                    CompleteRequest(req, txn.Id);
                    _context.SaveChanges();
                    tx.Commit();
                }
                catch
                {
                    SafeRollback(tx);
                    _context.ChangeTracker.Clear();
                    throw;
                }
            }

            // Phiếu thu Pending liên kết → từ chối theo luồng Phase 4 (best-effort sau commit).
            if (pendingPaymentToReject is > 0)
            {
                var rr = _finance.RejectReceipt(pendingPaymentToReject.Value,
                    $"Giao dịch ngân hàng bị từ chối: {reason.Trim()}",
                    actorId, $"{key}-rcptrej");
                return PartnerFinanceResult.Ok(
                    rr.Success
                        ? $"Đã từ chối giao dịch và phiếu thu {paymentCode}."
                        : $"Đã từ chối giao dịch; phiếu thu {paymentCode} chưa từ chối được: {rr.Message}",
                    transactionId);
            }
            return PartnerFinanceResult.Ok("Đã từ chối giao dịch ngân hàng.", transactionId);
        }

        // ---------- Khóa ----------

        private Partner? LockPartner(int partnerId) =>
            _context.Partners
                .FromSqlRaw("SELECT * FROM Partners WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0} AND IsDeleted = 0", partnerId)
                .AsNoTracking().FirstOrDefault();

        private PartnerBankTransaction? LockBankTransaction(int id) =>
            _context.PartnerBankTransactions
                .FromSqlRaw("SELECT * FROM PartnerBankTransactions WITH (UPDLOCK, HOLDLOCK) WHERE Id = {0}", id)
                .FirstOrDefault();

        // ---------- FinancialRequest (idempotency cấp request) ----------

        private static string Fingerprint(string requestType, params object?[] parts)
        {
            var raw = requestType + "|" + string.Join("|", parts.Select(p => p?.ToString() ?? ""));
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw))).ToLowerInvariant();
        }

        private PartnerFinanceResult? TryReplayRequest(string? requestKey, string requestType,
            string fingerprint, int partnerId, int actorId)
        {
            var existing = _context.FinancialRequests.AsNoTracking()
                .FirstOrDefault(r => r.RequestKey == requestKey);
            if (existing == null) return null;
            if (existing.RequestFingerprint != fingerprint)
                return PartnerFinanceResult.Fail("Khóa yêu cầu đã được dùng với nội dung khác.");
            if (existing.Status == "Completed")
                return PartnerFinanceResult.Ok("Yêu cầu đã được xử lý trước đó.", existing.ResultEntityId ?? 0);
            return PartnerFinanceResult.Fail("Yêu cầu đang được xử lý, vui lòng thử lại.");
        }

        private FinancialRequest? BeginRequest(string requestKey, string requestType,
            string fingerprint, int partnerId, int actorId)
        {
            try
            {
                var req = new FinancialRequest
                {
                    RequestKey = requestKey,
                    RequestType = requestType,
                    RequestFingerprint = fingerprint,
                    Status = "Processing",
                    PartnerId = partnerId > 0 ? partnerId : null,
                    CreatedBy = actorId,
                    CreatedAt = DateTime.Now
                };
                _context.FinancialRequests.Add(req);
                _context.SaveChanges();
                return req;
            }
            catch (DbUpdateException)
            {
                _context.ChangeTracker.Clear();
                return null;
            }
        }

        private void CompleteRequest(FinancialRequest req, int resultEntityId)
        {
            req.Status = "Completed";
            req.ResultEntityId = resultEntityId;
            req.CompletedAt = DateTime.Now;
        }

        private static PartnerAuditLog Audit(int? partnerId, int actorId, string action,
            string entityType, int entityId, string? before, string? after, string? reason = null) =>
            new()
            {
                PartnerId = partnerId,
                ActorId = actorId,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                BeforeData = before,
                AfterData = after,
                Reason = reason,
                Result = "Success",
                CreatedTime = DateTime.Now
            };
    }
}
