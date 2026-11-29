using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1080045.Shop.Admin.Extensions;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Admin.Controllers
{
    /// <summary>
    /// Đối soát sao kê ngân hàng Partner — Phase 7.
    /// Import → gợi ý → ghép thủ công/tạo phiếu thu Pending → xác nhận qua luồng phiếu thu hiện có.
    /// </summary>
    [Authorize]
    public class PartnerBankController : Controller
    {
        private const long MaxFileBytes = 2 * 1024 * 1024; // 2MB
        private const int MaxPreviewRows = 500;

        private readonly IPartnerBankReconciliationService _bank;
        private readonly IPartnerService _partnerService;

        public PartnerBankController(IPartnerBankReconciliationService bank, IPartnerService partnerService)
        {
            _bank = bank;
            _partnerService = partnerService;
        }

        private int ActorId => User.GetUserId() ?? 0;

        // ===== DANH SÁCH =====

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerBank, PermissionConstants.ManageSystem)]
        public IActionResult Index(int? status, DateTime? from, DateTime? to, string? account, int? partnerId)
        {
            ViewBag.Transactions = _bank.ListTransactions(status, from, to, account, partnerId);
            ViewBag.Partners = _partnerService.ListPartners();
            ViewBag.Status = status;
            ViewBag.From = from;
            ViewBag.To = to;
            ViewBag.Account = account;
            ViewBag.PartnerId = partnerId;
            ViewBag.Accounts = _bank.ListTransactions().Select(t => t.AccountIdentifier).Distinct().OrderBy(a => a).ToList();
            return View();
        }

        // ===== NHẬP SAO KÊ (xem trước → xác nhận) =====

        [HttpGet]
        [Permission(PermissionConstants.ImportPartnerBank, PermissionConstants.ManageSystem)]
        public IActionResult Import() => View();

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ImportPartnerBank, PermissionConstants.ManageSystem)]
        public async Task<IActionResult> ImportPreview(IFormFile? file, string? accountIdentifier)
        {
            var (content, error) = await ReadUploadAsync(file);
            if (error != null)
            {
                TempData["ErrorMessage"] = error;
                return RedirectToAction(nameof(Import));
            }
            var account = (accountIdentifier ?? "").Trim();
            if (account.Length == 0)
            {
                TempData["ErrorMessage"] = "Vui lòng nhập tài khoản ngân hàng nhận.";
                return RedirectToAction(nameof(Import));
            }

            var parsed = _bank.ParseStatement(content!);
            if (!parsed.Success)
            {
                TempData["ErrorMessage"] = parsed.Message;
                return RedirectToAction(nameof(Import));
            }

            ViewBag.FileName = file!.FileName;
            ViewBag.AccountIdentifier = account;
            ViewBag.Parse = parsed;
            ViewBag.RowsJson = JsonSerializer.Serialize(parsed.Rows);
            return View("ImportPreview");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ImportPartnerBank, PermissionConstants.ManageSystem)]
        public IActionResult ImportConfirm(string accountIdentifier, string fileName, string rowsJson)
        {
            List<PartnerBankStatementRow> rows;
            try
            {
                rows = JsonSerializer.Deserialize<List<PartnerBankStatementRow>>(rowsJson) ?? new();
            }
            catch
            {
                TempData["ErrorMessage"] = "Dữ liệu preview không hợp lệ, vui lòng import lại.";
                return RedirectToAction(nameof(Import));
            }
            var result = _bank.ImportRows(rows, accountIdentifier, fileName, ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            if (result.Errors.Count > 0)
                TempData["ErrorMessage"] = (TempData["ErrorMessage"]?.ToString() ?? "") +
                    " | Lỗi dòng: " + string.Join("; ", result.Errors.Take(5));
            return RedirectToAction(nameof(Index));
        }

        private static async Task<(string? Content, string? Error)> ReadUploadAsync(IFormFile? file)
        {
            if (file == null || file.Length == 0) return (null, "Chưa chọn file.");
            if (file.Length > MaxFileBytes) return (null, "File vượt quá 2MB.");
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (ext is not (".csv" or ".txt"))
                return (null, "Chỉ hỗ trợ file .csv/.txt (sao kê xuất CSV). Excel cần lưu dạng CSV trước.");
            using var reader = new StreamReader(file.OpenReadStream(), System.Text.Encoding.UTF8, true);
            return (await reader.ReadToEndAsync(), null);
        }

        // ===== CHI TIẾT =====

        [HttpGet]
        [Permission(PermissionConstants.ViewPartnerBank, PermissionConstants.ManageSystem)]
        public IActionResult TransactionDetail(int id, string? q)
        {
            var detail = _bank.GetTransactionDetail(id);
            if (detail == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy giao dịch.";
                return RedirectToAction(nameof(Index));
            }
            ViewBag.Detail = detail;
            ViewBag.Audit = _bank.GetTransactionAudit(id);
            ViewBag.Partners = _partnerService.ListPartners();
            ViewBag.Q = q;
            ViewBag.Candidates = string.IsNullOrWhiteSpace(q) ? null : _bank.SearchCandidates(id, q);
            return View();
        }

        // ===== HÀNH ĐỘNG =====

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.MatchPartnerBank, PermissionConstants.ManageSystem)]
        public IActionResult LinkToPayment(int id, int paymentId)
        {
            var result = _bank.LinkToPayment(id, paymentId, ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(TransactionDetail), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.MatchPartnerBank, PermissionConstants.ManageSystem)]
        public IActionResult CreatePaymentAndLink(int id, int partnerId)
        {
            var result = _bank.CreatePaymentAndLink(id, partnerId, ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(TransactionDetail), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ConfirmPartnerBank, PermissionConstants.ManageSystem)]
        public IActionResult ConfirmTransaction(int id)
        {
            var result = _bank.ConfirmTransaction(id, ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(TransactionDetail), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.RejectPartnerBank, PermissionConstants.ManageSystem)]
        public IActionResult RejectTransaction(int id, string reason)
        {
            var result = _bank.RejectTransaction(id, reason ?? "", ActorId, HttpContext.TraceIdentifier);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(TransactionDetail), new { id });
        }
    }
}
