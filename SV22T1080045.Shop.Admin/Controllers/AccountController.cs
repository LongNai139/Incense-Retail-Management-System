using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using SV22T1080045.Shop.Admin.Extensions;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.BusinessLayers;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.Common.Model.Users;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.Models;
using System.Security.Claims;

namespace SV22T1080045.Shop.Admin.Controllers
{
    public class AccountController : Controller
    {
        private readonly IAccountService _accountService;
        private readonly IPermissionService _permissionService;
        private readonly IAuthTicketService _authTicketService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AccountController> _logger;
        private readonly IMemoryCache _memoryCache;
        private const int MaxLoginFailCount = 5;
        private const int LockMinutes = 5;
        private const string LoginLockKeyPrefix = "login_lock_";
        private const string LoginFailKeyPrefix = "login_fail_";

        // Cảnh báo khi claim permissions quá lớn (cookie bị chia nhỏ khi vượt ~4KB)
        private const int PermissionClaimWarnLength = 2500;

        public AccountController(
            IAccountService accountService,
            IPermissionService permissionService,
            IAuthTicketService authTicketService,
            IConfiguration configuration,
            ILogger<AccountController> logger,
            IMemoryCache memoryCache)
        {
            _accountService = accountService;
            _permissionService = permissionService;
            _authTicketService = authTicketService;
            _configuration = configuration;
            _logger = logger;
            _memoryCache = memoryCache;
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return Redirect("/");

            if (User.IsInRole(CustomerRoles.Admin))
                return RedirectToAction("Index", "Management");

            if (User.HasAnyPermission(PermissionConstants.ViewOrder, PermissionConstants.ViewProduct,
                    PermissionConstants.ViewCustomer, PermissionConstants.ViewInventory, PermissionConstants.ViewDebt,
                    PermissionConstants.ViewReport, PermissionConstants.ViewRevenue, PermissionConstants.ManageSystem))
                return Redirect("/");

            if (User.IsInRole(CustomerRoles.Staff))
                return RedirectToAction("Index", "Staff");

            ViewBag.AuthMode = "Login";
            ViewBag.ReturnUrl = returnUrl;
            ViewBag.StorefrontUrl = GetStorefrontUrl();
            ViewBag.InfoMessage = TempData["LoginMessage"] as string;
            return View();
        }

        [HttpGet]
        [Authorize]
        public IActionResult AccessDenied()
        {
            ViewBag.StorefrontUrl = GetStorefrontUrl();
            ViewBag.ShowStorefrontLink = !User.IsInRole(CustomerRoles.Staff);

            if (User.IsInRole(CustomerRoles.Staff))
            {
                ViewBag.Title = "Không có quyền truy cập";
                ViewBag.Message = "Tài khoản Staff chỉ dùng khu vực /Staff. Trang Quản lý (/Management) dành cho Admin.";
                ViewBag.WorkspaceUrl = Url.Action("Index", "Staff");
                ViewBag.WorkspaceLabel = "Về khu Staff";
                return View();
            }

            if (User.IsInRole(CustomerRoles.Admin))
                return RedirectToAction("Index", "Management");

            if (User.Identity?.IsAuthenticated == true)
            {
                ViewBag.Title = "Không có quyền truy cập";
                ViewBag.Message = "Tài khoản hiện tại chưa được cấp quyền vào khu vực làm việc.";
                ViewBag.WorkspaceUrl = Url.Action(nameof(Profile), "Account");
                ViewBag.WorkspaceLabel = "Về hồ sơ";
                return View();
            }

            return RedirectToAction(nameof(Login));
        }

        [AcceptVerbs("GET", "POST")]
        public IActionResult Register()
        {
            return Redirect($"{GetStorefrontUrl()}/Account/Register");
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Error()
        {
            return View("~/Views/Shared/Error.cshtml");
        }

        /// <summary>
        /// Nhận vé đăng nhập một lần từ cửa hàng (7126) sau khi storefront đã
        /// xác thực — tạo cookie quản trị trên 7127. Không truyền mật khẩu.
        /// Endpoint này không có antiforgery token (cross-app POST) nên bắt buộc:
        /// 1) Origin/Referer phải là storefront đã cấu hình (chống login CSRF)
        /// 2) Vé phải còn hạn, đúng purpose và chưa từng được tiêu thụ
        ///    (consume là conditional UPDATE nguyên tử — không replay được)
        /// </summary>
        [HttpPost]
        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> BridgeLogin(string? ticket, string? returnUrl = null)
        {
            if (!IsRequestFromStorefront() || string.IsNullOrWhiteSpace(ticket))
                return RedirectToAction(nameof(Login), new { returnUrl });

            var customerId = _authTicketService.ConsumeBackofficeTicket(ticket);
            if (customerId == null)
                return RedirectToAction(nameof(Login), new { returnUrl });

            var customer = _accountService.GetCustomerById(customerId.Value);
            var roleName = _accountService.GetEffectiveRoleName(customer);
            if (customer == null || !_accountService.IsBackofficeRole(roleName))
                return RedirectToAction(nameof(Login), new { returnUrl });

            await SignInCustomerAsync(customer);

            if (string.Equals(roleName, CustomerRoles.Admin, StringComparison.OrdinalIgnoreCase))
                return RedirectToLocal(returnUrl, () => RedirectToAction("Index", "Management"));

            return RedirectToLocal(returnUrl, () => Redirect("/"));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(UserSignInRequest model, string? returnUrl = null)
        {
            var stopwatch = System.Diagnostics.Stopwatch.StartNew();
            _logger.LogInformation("Login attempt. Phone: {Phone}", PiiMask.Phone(model.Phone));

            ViewBag.AuthMode = "Login";
            ViewBag.ReturnUrl = returnUrl;
            ViewBag.StorefrontUrl = GetStorefrontUrl();

            if (!ModelState.IsValid)
            {
                var errors = string.Join(", ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
                _logger.LogWarning("ModelState invalid: {Errors}", errors);
                ModelState.AddModelError("", errors);
                return View(new LoginViewModel { Phone = model.Phone });
            }

            var lockKey = $"{LoginLockKeyPrefix}{model.Phone}";
            if (IsLoginLocked(lockKey))
            {
                _logger.LogWarning("Account locked until cache expiry. Phone: {Phone}", PiiMask.Phone(model.Phone));
                ModelState.AddModelError("", $"Bạn đã nhập sai quá nhiều lần. Vui lòng thử lại sau {LockMinutes} phút.");
                return View(new LoginViewModel { Phone = model.Phone });
            }

            var loginStart = System.Diagnostics.Stopwatch.StartNew();
            var customer = _accountService.Login(model.Phone, model.Password ?? string.Empty);
            loginStart.Stop();
            _logger.LogInformation("Login result: {Result}, DB time: {DbTime}ms", customer != null ? "Success" : "Failed", loginStart.ElapsedMilliseconds);

            if (customer != null)
            {
                var roleName = _accountService.GetEffectiveRoleName(customer);
                _logger.LogInformation("Customer found. ID: {CustomerId}, Role: {Role}", customer.Id, roleName);

                if (!_accountService.IsBackofficeRole(roleName))
                {
                    _logger.LogWarning("Role check failed. Role: {Role}", roleName);
                    ModelState.AddModelError("", "Số điện thoại hoặc mật khẩu không đúng!");
                    ViewBag.StorefrontUrl = GetStorefrontUrl();
                    return View(new LoginViewModel { Phone = model.Phone });
                }

                await SignInCustomerAsync(customer);

                ClearLoginFailures(model.Phone);

                _logger.LogInformation("Login successful. Customer ID: {CustomerId}, Role: {Role}, Total time: {TotalTime}ms", customer.Id, roleName, stopwatch.ElapsedMilliseconds);
                _logger.LogInformation("Redirecting to Admin: {IsAdmin}", string.Equals(roleName, CustomerRoles.Admin, StringComparison.OrdinalIgnoreCase));

                if (string.Equals(roleName, CustomerRoles.Admin, StringComparison.OrdinalIgnoreCase))
                    return RedirectToLocal(returnUrl, () => RedirectToAction("Index", "Management"));

                return RedirectToLocal(returnUrl, () => Redirect("/"));
            }

            if (!RegisterLoginFailure(model.Phone))
            {
                ModelState.AddModelError("", $"Bạn đã nhập sai quá nhiều lần. Vui lòng thử lại sau {LockMinutes} phút.");
            }
            else
            {
                ModelState.AddModelError("", "Số điện thoại hoặc mật khẩu không đúng!");
            }

            return View(new LoginViewModel { Phone = model.Phone });
        }

        [Authorize]
        [HttpGet]
        public IActionResult Profile()
        {
            var customer = GetCurrentCustomer();
            if (customer == null)
                return RedirectToAction(nameof(Login));

            return View(customer.ToProfileViewModel());
        }

        [Authorize]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(ProfileViewModel model)
        {
            var customerId = GetCurrentCustomerId();
            if (customerId <= 0)
                return RedirectToAction(nameof(Login));

            if (!ModelState.IsValid)
                return View(model);

            var updated = _accountService.UpdateProfile(customerId, model.CustomerName, model.Email, model.Address);
            if (!updated)
            {
                ModelState.AddModelError(string.Empty, "Không thể cập nhật thông tin cá nhân. Vui lòng thử lại.");
                return View(model);
            }

            var customer = _accountService.GetCustomerById(customerId);
            if (customer != null)
                await SignInCustomerAsync(customer);

            TempData["SuccessMessage"] = "Đã lưu thông tin cá nhân.";
            return RedirectToAction(nameof(Profile));
        }

        [HttpPost]
        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> LogoutBridge()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Content("OK");
        }

        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            ViewBag.StorefrontLogoutUrl = $"{GetStorefrontUrl()}/Account/LogoutBridge";
            ViewBag.StorefrontLoginUrl = Url.Action(nameof(Login), "Account"); // /Account/Login trên 7127
            return View("StorefrontLogoutBridge");
        }

        private async Task SignInCustomerAsync(Customer customer)
        {
            // Đăng nhập là phiên mới: hủy phiên cũ trước để không lẫn danh tính
            // khi hai ứng dụng dùng chung host (cookie không phân biệt theo cổng).
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            var roleName = _accountService.GetEffectiveRoleName(customer);
            var permissionCodes = _permissionService.GetUserPermissionCodes(customer.Id);
            var claims = AuthorizationExtensions.BuildBackofficeClaims(customer, roleName, permissionCodes);

            var permissionClaim = claims.FirstOrDefault(c => c.Type == AuthorizationExtensions.PermissionClaimType);
            if (permissionClaim != null && permissionClaim.Value.Length > PermissionClaimWarnLength)
            {
                _logger.LogWarning(
                    "Permission claim is large ({Length} chars, {Count} permissions) for customer {CustomerId}",
                    permissionClaim.Value.Length, permissionCodes.Count, customer.Id);
            }

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);
        }

        private Customer? GetCurrentCustomer()
        {
            var customerId = GetCurrentCustomerId();
            return customerId <= 0 ? null : _accountService.GetCustomerById(customerId);
        }

        private int GetCurrentCustomerId() => User.GetUserId() ?? 0;

        private bool IsLoginLocked(string lockKey)
        {
            return _memoryCache.TryGetValue(lockKey, out DateTime lockTime) && lockTime > DateTime.Now;
        }

        // Trả về true nếu chưa bị khóa (đếm fail bình thường), false nếu vừa chạm ngưỡng khóa
        private bool RegisterLoginFailure(string phone)
        {
            var failKey = $"{LoginFailKeyPrefix}{phone}";
            var failCount = _memoryCache.TryGetValue(failKey, out int c) ? c + 1 : 1;

            _logger.LogWarning("Login failed. Phone: {Phone}, Fail count: {FailCount}", PiiMask.Phone(phone), failCount);

            if (failCount >= MaxLoginFailCount)
            {
                _logger.LogWarning("Account locked. Phone: {Phone}", PiiMask.Phone(phone));
                _memoryCache.Set($"{LoginLockKeyPrefix}{phone}",
                    DateTime.Now.AddMinutes(LockMinutes),
                    TimeSpan.FromMinutes(LockMinutes + 1));
                _memoryCache.Remove(failKey);
                return false;
            }

            _memoryCache.Set(failKey, failCount, TimeSpan.FromMinutes(LockMinutes));
            return true;
        }

        private void ClearLoginFailures(string phone)
        {
            _memoryCache.Remove($"{LoginFailKeyPrefix}{phone}");
            _memoryCache.Remove($"{LoginLockKeyPrefix}{phone}");
        }

        private bool IsRequestFromStorefront()
        {
            if (!Uri.TryCreate(GetStorefrontUrl(), UriKind.Absolute, out var expected))
                return false;

            var origin = Request.Headers["Origin"].FirstOrDefault()
                ?? Request.Headers["Referer"].FirstOrDefault();
            if (string.IsNullOrWhiteSpace(origin) || !Uri.TryCreate(origin, UriKind.Absolute, out var actual))
                return false;

            return string.Equals(actual.Host, expected.Host, StringComparison.OrdinalIgnoreCase)
                && actual.Port == expected.Port;
        }

        private string GetStorefrontUrl()
        {
            return (_configuration["AppHosts:StorefrontUrl"] ?? "https://localhost:7126").TrimEnd('/');
        }

        private IActionResult RedirectToLocal(string? returnUrl, Func<IActionResult> fallback)
        {
            if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            return fallback();
        }
    }
}
