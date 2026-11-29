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
    /// Quản lý đối tác (Partner) — master data Phase 1A.
    /// Partner độc lập với Customer, không dùng chung financial flow.
    /// </summary>
    [Authorize]
    public class PartnerController : Controller
    {
        private readonly IPartnerService _partnerService;
        private readonly IPartnerOrderService _partnerOrderService;

        public PartnerController(IPartnerService partnerService, IPartnerOrderService partnerOrderService)
        {
            _partnerService = partnerService;
            _partnerOrderService = partnerOrderService;
        }

        // ===== DANH SÁCH & FORM ĐỐI TÁC =====

        [HttpGet]
        [Permission(PermissionConstants.ViewPartner, PermissionConstants.ManagePartner, PermissionConstants.ManageSystem)]
        public IActionResult Index(string? search, string? status)
        {
            ViewBag.Partners = _partnerService.ListPartners(search, status);
            ViewBag.Search = search;
            ViewBag.Status = status;
            ViewBag.EditingPartner = null;
            return View();
        }

        [HttpGet]
        [Permission(PermissionConstants.ViewPartner, PermissionConstants.ManagePartner, PermissionConstants.ManageSystem)]
        public IActionResult Edit(int? id)
        {
            var partner = id.HasValue && id.Value > 0 ? _partnerService.GetPartner(id.Value) : null;
            if (id.HasValue && id.Value > 0 && partner == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy đối tác.";
                return RedirectToAction(nameof(Index));
            }

            ViewBag.Partners = _partnerService.ListPartners();
            ViewBag.EditingPartner = partner;
            ViewBag.AuditLogs = partner != null ? _partnerService.ListAuditLogs(partner.Id, 50) : null;
            return View("Index");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManagePartner, PermissionConstants.ManageSystem)]
        public IActionResult Save(PartnerSaveRequest request, string? reason)
        {
            if (!TryGetActorId(out var actorId))
                return ShowForm(request, "Không xác định được người thực hiện.");

            if (!ModelState.IsValid)
                return ShowForm(request, "Dữ liệu nhập không hợp lệ. Vui lòng kiểm tra lại các trường số.");

            if (request.Id > 0)
            {
                var result = _partnerService.UpdatePartner(request, actorId, reason);
                if (result.Success)
                {
                    TempData["SuccessMessage"] = result.Message;
                    return RedirectToAction(nameof(Index));
                }
                return ShowForm(request, result.Message);
            }

            var created = _partnerService.CreatePartner(request, actorId, reason);
            if (created.Success)
            {
                TempData["SuccessMessage"] = created.Message;
                return RedirectToAction(nameof(Index));
            }
            return ShowForm(request, created.Message);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManagePartner, PermissionConstants.ManageSystem)]
        public IActionResult ChangeStatus(int id, string status, string? reason)
        {
            if (!TryGetActorId(out var actorId))
            {
                TempData["ErrorMessage"] = "Không xác định được người thực hiện.";
                return RedirectToAction(nameof(Index));
            }
            var result = _partnerService.ChangePartnerStatus(id, status, actorId, reason);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManagePartner, PermissionConstants.ManageSystem)]
        public IActionResult Delete(int id)
        {
            if (!TryGetActorId(out var actorId))
            {
                TempData["ErrorMessage"] = "Không xác định được người thực hiện.";
                return RedirectToAction(nameof(Index));
            }
            var result = _partnerService.DeletePartner(id, actorId);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Index));
        }

        // ===== BẢNG GIÁ ĐỐI TÁC =====

        [HttpGet]
        [Permission(PermissionConstants.ViewPartner, PermissionConstants.ManagePartnerPrice, PermissionConstants.ManageSystem)]
        public IActionResult Prices(int? productId, int? partnerId)
        {
            ViewBag.Prices = _partnerService.ListPrices(productId, partnerId);
            ViewBag.Products = _partnerService.ListActiveProducts();
            ViewBag.Partners = _partnerService.ListActivePartners();
            ViewBag.FilterProductId = productId;
            ViewBag.FilterPartnerId = partnerId;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManagePartnerPrice, PermissionConstants.ManageSystem)]
        public IActionResult SavePrice(int productId, int? partnerId, decimal unitPrice, DateTime effectiveFrom)
        {
            if (!TryGetActorId(out var actorId))
            {
                TempData["ErrorMessage"] = "Không xác định được người thực hiện.";
                return RedirectToAction(nameof(Prices), new { productId, partnerId });
            }
            var result = _partnerService.SetPartnerPrice(productId, partnerId, unitPrice, effectiveFrom, actorId);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Prices), new { productId, partnerId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManagePartnerPrice, PermissionConstants.ManageSystem)]
        public IActionResult DeletePrice(int id, int? productId, int? partnerId)
        {
            if (!TryGetActorId(out var actorId))
            {
                TempData["ErrorMessage"] = "Không xác định được người thực hiện.";
                return RedirectToAction(nameof(Prices), new { productId, partnerId });
            }
            var result = _partnerService.DeletePrice(id, actorId);
            TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            return RedirectToAction(nameof(Prices), new { productId, partnerId });
        }

        // ===== TẠO ĐƠN ĐỐI TÁC (Phase 2) =====

        /// <summary>
        /// Form tạo đơn bán sỉ. partnerId trống → chỉ hiện chọn đối tác;
        /// có partnerId → hiện danh sách sản phẩm kèm giá sỉ hiệu lực.
        /// </summary>
        [HttpGet]
        [Permission(PermissionConstants.ViewPartner, PermissionConstants.ManagePartner, PermissionConstants.ManageSystem)]
        public IActionResult CreateOrder(int? partnerId)
        {
            if (partnerId is > 0)
            {
                var form = _partnerOrderService.GetFormData(partnerId.Value);
                if (form == null)
                {
                    TempData["ErrorMessage"] = "Đối tác không tồn tại hoặc không ở trạng thái hoạt động.";
                    return RedirectToAction(nameof(Index));
                }
                ViewBag.FormData = form;
                ViewBag.Submitted = null;
                return View();
            }

            ViewBag.Partners = _partnerService.ListActivePartners();
            ViewBag.FormData = null;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManagePartner, PermissionConstants.ManageSystem)]
        public IActionResult CreateOrder(PartnerOrderSubmitInput input)
        {
            if (!TryGetActorId(out var actorId))
            {
                TempData["ErrorMessage"] = "Không xác định được người thực hiện.";
                return RedirectToAction(nameof(CreateOrder), new { partnerId = input?.PartnerId });
            }

            var result = _partnerOrderService.CreateOrder(input, actorId);
            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction("Orders", "Management");
            }

            // Thất bại → đổ lại form kèm dữ liệu đã nhập để người dùng sửa và thử lại.
            TempData["ErrorMessage"] = result.Message;
            if (input != null && input.PartnerId > 0)
            {
                var form = _partnerOrderService.GetFormData(input.PartnerId);
                if (form != null)
                {
                    ViewBag.FormData = form;
                    ViewBag.Submitted = input;
                    return View();
                }
            }
            return RedirectToAction(nameof(CreateOrder), new { partnerId = input?.PartnerId });
        }

        // ===== PRIVATE =====

        private bool TryGetActorId(out int actorId)
        {
            actorId = User.GetUserId() ?? 0;
            return actorId > 0;
        }

        /// <summary>
        /// Đổ lại form Index với dữ liệu người dùng đã nhập khi validation/save thất bại.
        /// </summary>
        private IActionResult ShowForm(PartnerSaveRequest request, string errorMessage)
        {
            TempData["ErrorMessage"] = errorMessage;

            var editing = request.ToPartner();
            if (request.Id > 0)
            {
                var dbPartner = _partnerService.GetPartner(request.Id);
                if (dbPartner != null)
                    editing.PartnerCode = dbPartner.PartnerCode; // chỉ để hiển thị tiêu đề
            }

            ViewBag.Partners = _partnerService.ListPartners();
            ViewBag.Search = null;
            ViewBag.Status = null;
            ViewBag.EditingPartner = editing;
            ViewBag.AuditLogs = request.Id > 0 ? _partnerService.ListAuditLogs(request.Id, 50) : null;
            return View("Index");
        }
    }
}
