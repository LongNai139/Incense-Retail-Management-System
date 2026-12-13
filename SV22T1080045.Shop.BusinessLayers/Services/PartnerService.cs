using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SV22T1080045.Shop.Abstractions.Contracts.Partners;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.BusinessLayers.Services
{
    /// <summary>
    /// Partner master data — Phase 1A. Partner độc lập với Customer,
    /// không dùng chung identity hay financial flow.
    /// </summary>
    public class PartnerService : IPartnerService
    {
        private static readonly HashSet<string> ValidStatuses = new(StringComparer.OrdinalIgnoreCase)
            { "Active", "Suspended", "Closed" };
        private static readonly HashSet<string> ValidArrangements = new(StringComparer.OrdinalIgnoreCase)
            { "Prepaid", "Cod", "Postpaid" };

        private readonly IPartnerDAL _dal;
        private readonly ShopDbContext _context;

        public PartnerService(IPartnerDAL dal, ShopDbContext context)
        {
            _dal = dal;
            _context = context;
        }

        // ===== Partner =====

        public List<Partner> ListPartners(string? search = null, string? status = null)
            => _dal.ListPartners(search, status);

        public Partner? GetPartner(int id) => _dal.GetPartnerById(id);

        public List<Partner> ListActivePartners()
            => _dal.ListPartners(status: "Active");

        public (bool Success, string Message, int Id) CreatePartner(PartnerSaveRequest request, int actorId, string? reason = null)
        {
            if (actorId <= 0)
                return (false, "Không xác định được người thực hiện.", 0);
            var partner = request.ToPartner();
            var error = ValidatePartner(partner, excludeId: 0, out var normalizedCode);
            if (error != null)
                return (false, error, 0);

            // PartnerCode tự sinh PP0001…; nếu client truyền mã thì kiểm tra trùng
            if (string.IsNullOrWhiteSpace(normalizedCode))
                normalizedCode = _dal.GetNextPartnerCode();
            else if (_dal.PartnerCodeExists(normalizedCode, 0))
                return (false, "Mã đối tác đã tồn tại.", 0);

            partner.PartnerCode = normalizedCode;
            partner.CreatedBy = actorId;
            partner.CreatedTime = DateTime.Now;
            partner.Status = NormalizeStatus(partner.Status) ?? "Active";
            partner.DefaultPaymentArrangement = NormalizeArrangement(partner.DefaultPaymentArrangement) ?? "Postpaid";

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var id = _dal.AddPartner(partner);
                WriteAudit(id, actorId, "Partner.Create", "Partner", id, null, partner, reason);
                tx.Commit();
                return (true, "Tạo đối tác thành công.", id);
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                tx.Rollback();
                return (false, "Mã đối tác hoặc mã số thuế đã tồn tại.", 0);
            }
        }

        public (bool Success, string Message) UpdatePartner(PartnerSaveRequest request, int actorId, string? reason = null)
        {
            if (actorId <= 0)
                return (false, "Không xác định được người thực hiện.");
            var existing = _dal.GetPartnerById(request.Id);
            if (existing == null)
                return (false, "Đối tác không tồn tại.");

            // Chỉ áp các trường editable từ request; trường hệ thống giữ nguyên từ bản ghi hiện có.
            var partner = request.ToPartner();
            partner.PartnerCode = existing.PartnerCode; // mã không đổi sau tạo
            partner.CreatedBy = existing.CreatedBy;
            partner.CreatedTime = existing.CreatedTime;
            partner.UpdatedTime = existing.UpdatedTime;
            partner.IsDeleted = existing.IsDeleted;
            partner.EmailVerified = existing.EmailVerified;
            partner.EmailVerifiedAt = existing.EmailVerifiedAt;

            var error = ValidatePartner(partner, excludeId: partner.Id, out _);
            if (error != null)
                return (false, error);

            partner.Status = NormalizeStatus(partner.Status) ?? "Active";
            partner.DefaultPaymentArrangement = NormalizeArrangement(partner.DefaultPaymentArrangement) ?? "Postpaid";

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var ok = _dal.UpdatePartner(partner);
                if (!ok)
                {
                    tx.Rollback();
                    return (false, "Không thể cập nhật đối tác.");
                }
                WriteAudit(partner.Id, actorId, "Partner.Update", "Partner", partner.Id, existing, partner, reason);
                tx.Commit();
                return (true, "Cập nhật đối tác thành công.");
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                tx.Rollback();
                return (false, "Mã số thuế đã tồn tại.");
            }
        }

        public (bool Success, string Message) ChangePartnerStatus(int id, string status, int actorId, string? reason = null)
        {
            if (actorId <= 0)
                return (false, "Không xác định được người thực hiện.");
            var partner = _dal.GetPartnerById(id);
            if (partner == null)
                return (false, "Đối tác không tồn tại.");

            var normalized = NormalizeStatus(status);
            if (normalized == null)
                return (false, "Trạng thái không hợp lệ.");

            var before = JsonSerializer.Serialize(new { partner.Status });
            var after = JsonSerializer.Serialize(new { Status = normalized });

            using var tx = _context.Database.BeginTransaction();
            try
            {
                // Re-read tracked entity để update đúng một trường
                var tracked = _context.Partners.First(p => p.Id == id);
                tracked.Status = normalized;
                tracked.UpdatedTime = DateTime.Now;
                _context.SaveChanges();
                WriteAudit(id, actorId, "Partner.Status.Change", "Partner", id, before, after, reason);
                tx.Commit();
                return (true, "Cập nhật trạng thái thành công.");
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        public (bool Success, string Message) DeletePartner(int id, int actorId)
        {
            if (actorId <= 0)
                return (false, "Không xác định được người thực hiện.");
            var partner = _dal.GetPartnerById(id);
            if (partner == null)
                return (false, "Đối tác không tồn tại.");

            using var tx = _context.Database.BeginTransaction();
            try
            {
                var tracked = _context.Partners.First(p => p.Id == id);
                tracked.IsDeleted = true;
                tracked.UpdatedTime = DateTime.Now;
                _context.SaveChanges();
                WriteAudit(id, actorId, "Partner.Delete", "Partner", id, partner, null, null);
                tx.Commit();
                return (true, "Đã xóa đối tác.");
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        // ===== PartnerPrice =====

        public List<PartnerPrice> ListPrices(int? productId = null, int? partnerId = null)
            => _dal.ListPrices(productId, partnerId);

        public PartnerPrice? GetPrice(int id) => _dal.GetPriceById(id);

        public (bool Success, string Message, int Id) SetPartnerPrice(int productId, int? partnerId,
            decimal unitPrice, DateTime effectiveFrom, int actorId)
        {
            if (actorId <= 0)
                return (false, "Không xác định được người thực hiện.", 0);
            if (unitPrice <= 0)
                return (false, "Đơn giá phải lớn hơn 0.", 0);
            if (unitPrice != decimal.Truncate(unitPrice))
                return (false, "Đơn giá phải là số nguyên (VND).", 0);
            if (!_dal.ProductExists(productId))
                return (false, "Sản phẩm không tồn tại.", 0);
            if (partnerId.HasValue && _dal.GetPartnerById(partnerId.Value) == null)
                return (false, "Đối tác không tồn tại.", 0);

            using var tx = _context.Database.BeginTransaction();
            try
            {
                // Khóa range các bản ghi giá của (ProductId, PartnerId) — chống overlap race
                var existing = _dal.ListPricesForUpdate(productId, partnerId);

                // Invariant: các khoảng [EffectiveFrom, EffectiveTo) không giao nhau.
                // Khoảng mới luôn là [effectiveFrom, ∞):
                // - Row đang mở (EffectiveTo null) được đóng tại effectiveFrom → hai khoảng
                //   kề nhau, không chồng. Bắt buộc effectiveFrom sau EffectiveFrom của row mở.
                // - Row đã đóng [s,e): khoảng mới chồng lấn iff effectiveFrom < e
                //   (vì khoảng mới kéo dài tới ∞, luôn chạm mọi khoảng bắt đầu sau nó).
                //   → reject nếu tồn tại row đóng có EffectiveTo > effectiveFrom,
                //   kể cả khi không còn row mở (vd sau khi xóa giá hiện hành).
                var openRows = existing.Where(p => p.EffectiveTo == null).ToList();
                if (openRows.Count > 1)
                {
                    tx.Rollback();
                    return (false, "Dữ liệu bảng giá không nhất quán (nhiều khoảng hiện hành). Liên hệ quản trị.", 0);
                }

                var overlapsClosed = existing.Any(p =>
                    p.EffectiveTo != null && effectiveFrom < p.EffectiveTo);
                if (overlapsClosed)
                {
                    tx.Rollback();
                    return (false,
                        $"Ngày hiệu lực {effectiveFrom:dd/MM/yyyy} chồng lấn khoảng giá đã tồn tại. " +
                        "Hãy chọn ngày sau khi giá cũ hết hiệu lực.", 0);
                }

                var current = openRows.FirstOrDefault();
                if (current != null)
                {
                    if (effectiveFrom <= current.EffectiveFrom)
                    {
                        tx.Rollback();
                        return (false,
                            $"Ngày hiệu lực phải sau {current.EffectiveFrom:dd/MM/yyyy} " +
                            "(ngày bắt đầu của giá hiện hành).", 0);
                    }
                    current.EffectiveTo = effectiveFrom;
                    current.UpdatedTime = DateTime.Now;
                    _dal.UpdatePrice(current);
                }

                var price = new PartnerPrice
                {
                    ProductId = productId,
                    PartnerId = partnerId,
                    UnitPrice = unitPrice,
                    EffectiveFrom = effectiveFrom,
                    EffectiveTo = null,
                    CreatedBy = actorId,
                    CreatedTime = DateTime.Now
                };
                var id = _dal.AddPrice(price);
                WriteAudit(partnerId, actorId, "Partner.Price.Set", "PartnerPrice", id,
                    current == null ? null : JsonSerializer.Serialize(new { current.Id, current.UnitPrice, current.EffectiveFrom }),
                    JsonSerializer.Serialize(new { price.ProductId, price.PartnerId, price.UnitPrice, price.EffectiveFrom }),
                    null);
                tx.Commit();
                return (true, "Cập nhật bảng giá thành công.", id);
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        public (bool Success, string Message) DeletePrice(int id, int actorId)
        {
            if (actorId <= 0)
                return (false, "Không xác định được người thực hiện.");
            var price = _dal.GetPriceById(id);
            if (price == null)
                return (false, "Bản ghi giá không tồn tại.");

            using var tx = _context.Database.BeginTransaction();
            try
            {
                // Khóa cùng range (ProductId, PartnerId) như SetPartnerPrice để serialize
                // xóa ↔ tạo giá, rồi kiểm tra lại row còn tồn tại trong phạm vi khóa.
                var locked = _dal.ListPricesForUpdate(price.ProductId, price.PartnerId);
                if (!locked.Any(p => p.Id == id))
                {
                    tx.Rollback();
                    return (false, "Bản ghi giá không còn tồn tại.");
                }
                _dal.SoftDeletePrice(id);
                WriteAudit(price.PartnerId, actorId, "Partner.Price.Delete", "PartnerPrice", id,
                    JsonSerializer.Serialize(new { price.ProductId, price.PartnerId, price.UnitPrice, price.EffectiveFrom }),
                    null, null);
                tx.Commit();
                return (true, "Đã xóa bản ghi giá.");
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        // ===== NHẬT KÝ =====

        public List<PartnerAuditLog> ListAuditLogs(int? partnerId = null, int take = 100)
            => _dal.ListAuditLogs(partnerId, take);

        public List<Product> ListActiveProducts() => _dal.ListActiveProducts();

        // ===== PRIVATE =====

        private string? ValidatePartner(Partner partner, int excludeId, out string normalizedCode)
        {
            normalizedCode = partner.PartnerCode?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(partner.CompanyName))
                return "Tên công ty không được để trống.";
            if (partner.CompanyName.Trim().Length > 200)
                return "Tên công ty tối đa 200 ký tự.";

            if (!string.IsNullOrWhiteSpace(partner.TaxCode))
            {
                var taxCode = partner.TaxCode.Trim();
                if (taxCode.Length > 20)
                    return "Mã số thuế tối đa 20 ký tự.";
                if (_dal.TaxCodeExists(taxCode, excludeId))
                    return "Mã số thuế đã tồn tại.";
                partner.TaxCode = taxCode;
            }
            else
            {
                partner.TaxCode = null;
            }

            if (!string.IsNullOrWhiteSpace(partner.Email))
            {
                var email = partner.Email.Trim();
                if (email.Length > 200 || !email.Contains('@'))
                    return "Email không hợp lệ.";
                partner.Email = email;
            }
            else
            {
                partner.Email = null;
                partner.EmailVerified = false;
                partner.EmailVerifiedAt = null;
            }

            if (partner.CreditLimit.HasValue && partner.CreditLimit.Value < 0)
                return "Hạn mức công nợ không được âm.";

            if (partner.PaymentTermDays.HasValue && partner.PaymentTermDays.Value < 0)
                return "Số ngày thanh toán không được âm.";

            if (!string.IsNullOrWhiteSpace(partner.Status) && NormalizeStatus(partner.Status) == null)
                return "Trạng thái không hợp lệ (Active/Suspended/Closed).";

            if (!string.IsNullOrWhiteSpace(partner.DefaultPaymentArrangement)
                && NormalizeArrangement(partner.DefaultPaymentArrangement) == null)
                return "Hình thức thanh toán mặc định không hợp lệ (Prepaid/Cod/Postpaid).";

            return null;
        }

        private static string? NormalizeStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status))
                return "Active";
            var s = char.ToUpperInvariant(status.Trim()[0]) + status.Trim()[1..].ToLowerInvariant();
            return ValidStatuses.Contains(s) ? s : null;
        }

        private static string? NormalizeArrangement(string? arrangement)
        {
            if (string.IsNullOrWhiteSpace(arrangement))
                return "Postpaid";
            var a = char.ToUpperInvariant(arrangement.Trim()[0]) + arrangement.Trim()[1..].ToLowerInvariant();
            return ValidArrangements.Contains(a) ? a : null;
        }

        private static bool IsUniqueViolation(DbUpdateException ex)
        {
            // SQL Server báo lỗi index duy nhất/constraint bằng mã 2601/2627
            var msg = ex.InnerException?.Message ?? ex.Message;
            return msg.Contains("2601") || msg.Contains("2627") || msg.Contains("duplicate key");
        }

        private void WriteAudit(int? partnerId, int actorId, string action, string entityType,
            int entityId, object? before, object? after, string? reason)
        {
            string? beforeJson = before is string s1 ? s1 : before == null ? null : JsonSerializer.Serialize(before);
            string? afterJson = after is string s2 ? s2 : after == null ? null : JsonSerializer.Serialize(after);

            _dal.AddAuditLog(new PartnerAuditLog
            {
                PartnerId = partnerId,
                ActorId = actorId,
                Action = action,
                EntityType = entityType,
                EntityId = entityId,
                BeforeData = beforeJson,
                AfterData = afterJson,
                Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
                Result = "Success",
                CreatedTime = DateTime.Now
            });
        }
    }
}
