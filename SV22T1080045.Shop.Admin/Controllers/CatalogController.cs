using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;

namespace SV22T1080045.Shop.Admin.Controllers
{
    /// <summary>
    /// Quản lý danh mục sản phẩm và đơn vị tính (dữ liệu nền cho sản phẩm).
    /// </summary>
    [Authorize]
    public class CatalogController : Controller
    {
        private readonly ICategoryService _categoryService;
        private readonly IUnitService _unitService;

        public CatalogController(ICategoryService categoryService, IUnitService unitService)
        {
            _categoryService = categoryService;
            _unitService = unitService;
        }

        // ===== DANH MỤC =====

        [HttpGet]
        [Permission(PermissionConstants.ManageCategory, PermissionConstants.ManageSystem)]
        public IActionResult Categories()
        {
            ViewBag.Categories = _categoryService.ListCategories();
            ViewBag.EditingCategory = null;
            return View();
        }

        [HttpGet]
        [Permission(PermissionConstants.ManageCategory, PermissionConstants.ManageSystem)]
        public IActionResult EditCategory(int? id)
        {
            var category = id.HasValue && id.Value > 0 ? _categoryService.GetById(id.Value) : null;
            if (id.HasValue && id.Value > 0 && category == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy danh mục.";
                return RedirectToAction(nameof(Categories));
            }

            ViewBag.Categories = _categoryService.ListCategories();
            ViewBag.EditingCategory = category;
            return View("Categories");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManageCategory, PermissionConstants.ManageSystem)]
        public IActionResult SaveCategory(int id, string categoryName, string? description)
        {
            var category = new Category { Id = id, CategoryName = categoryName, Description = description };
            if (id > 0)
            {
                var result = _categoryService.Update(category);
                TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            }
            else
            {
                var result = _categoryService.Add(category);
                TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            }
            return RedirectToAction(nameof(Categories));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManageCategory, PermissionConstants.ManageSystem)]
        public IActionResult DeleteCategory(int id)
        {
            var (success, message) = _categoryService.Delete(id);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
            return RedirectToAction(nameof(Categories));
        }

        // ===== ĐƠN VỊ TÍNH =====

        [HttpGet]
        [Permission(PermissionConstants.ManageUnit, PermissionConstants.ManageSystem)]
        public IActionResult Units()
        {
            ViewBag.Units = _unitService.ListUnits();
            ViewBag.EditingUnit = null;
            return View();
        }

        [HttpGet]
        [Permission(PermissionConstants.ManageUnit, PermissionConstants.ManageSystem)]
        public IActionResult EditUnit(int? id)
        {
            var unit = id.HasValue && id.Value > 0 ? _unitService.GetById(id.Value) : null;
            if (id.HasValue && id.Value > 0 && unit == null)
            {
                TempData["ErrorMessage"] = "Không tìm thấy đơn vị tính.";
                return RedirectToAction(nameof(Units));
            }

            ViewBag.Units = _unitService.ListUnits();
            ViewBag.EditingUnit = unit;
            return View("Units");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManageUnit, PermissionConstants.ManageSystem)]
        public IActionResult SaveUnit(int id, string unitName)
        {
            var unit = new Unit { Id = id, UnitName = unitName };
            if (id > 0)
            {
                var result = _unitService.Update(unit);
                TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            }
            else
            {
                var result = _unitService.Add(unit);
                TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            }
            return RedirectToAction(nameof(Units));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Permission(PermissionConstants.ManageUnit, PermissionConstants.ManageSystem)]
        public IActionResult DeleteUnit(int id)
        {
            var (success, message) = _unitService.Delete(id);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
            return RedirectToAction(nameof(Units));
        }
    }
}
