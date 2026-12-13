using Microsoft.AspNetCore.Mvc;
using SV22T1080045.Shop.Abstractions;
using SV22T1080045.Shop.Abstractions.Models;
using SV22T1080045.Shop.BusinessLayers;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.Models.Mappers;
using SV22T1080045.Shop.Models.Requests.Checkout;
using SV22T1080045.Shop.Models.ViewModels.Cart;
using SV22T1080045.Shop.Models.ViewModels.Checkout;
using SV22T1080045.Shop.Payments.MoMo;
using SV22T1080045.Shop.Payments.VietQr;
using SV22T1080045.Shop.Payments.VnPay;
using System.Security.Claims;

namespace SV22T1080045.Shop.Controllers
{
    public class CheckoutController : Controller
    {
        private const string LastShippingAddressSessionKeyPrefix = "CHECKOUT_LAST_SHIPPING_ADDRESS_";
        private const string VerifiedPhoneSessionKey = "verified_phone";
        private const string CheckoutIdempotencySessionKey = "checkout_idempotency_key";

        private readonly IAccountService _accountService;
        private readonly ICartService _cartService;
        private readonly IGuestOrderService _guestOrderService;
        private readonly IOrderService _orderService;
        private readonly IVoucherService _voucherService;
        private readonly IVnPayService _vnPayService;
        private readonly IMoMoService _moMoService;
        private readonly IVietQrService _vietQrService;
        private readonly ILogger<CheckoutController> _logger;

        public CheckoutController(
            IOrderService orderService,
            ICartService cartService,
            IGuestOrderService guestOrderService,
            IVoucherService voucherService,
            IAccountService accountService,
            IVnPayService vnPayService,
            IMoMoService moMoService,
            IVietQrService vietQrService,
            ILogger<CheckoutController> logger)
        {
            _orderService = orderService;
            _cartService = cartService;
            _guestOrderService = guestOrderService;
            _voucherService = voucherService;
            _accountService = accountService;
            _vnPayService = vnPayService;
            _moMoService = moMoService;
            _vietQrService = vietQrService;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Index(string? voucherCode = null)
        {
            var cart = _cartService.GetCart();
            if (!cart.Any())
                return RedirectToAction("Index", "Cart");

            var input = BuildDefaultInput();
            input.VoucherCode = voucherCode?.Trim();
            // Idempotency key gắn với phiên checkout: F5/refresh giữ nguyên key
            // → retry/double-submit vẫn dedupe về cùng một đơn.
            input.IdempotencyKey = GetOrCreateCheckoutIdempotencyKey();

            ViewBag.VnPayConfigured = _vnPayService.IsConfigured;
            ViewBag.MoMoConfigured = _moMoService.IsConfigured;
            ViewBag.VietQrConfigured = _vietQrService.IsConfigured;

            return View(BuildViewModel(cart, input));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> PlaceOrder(CheckoutInput input, CancellationToken cancellationToken)
        {
            var cart = _cartService.GetCart();
            if (!cart.Any())
                return RedirectToAction("Index", "Cart");

            input.ShippingPhone = PhoneNumberHelper.NormalizeVietnameseMobile(input.ShippingPhone);

            if (!ModelState.IsValid)
            {
                SetPaymentConfigFlags();
                return View("Index", BuildViewModel(cart, input));
            }

            if (!IsPaymentMethodSupported(input.PaymentMethod, out var paymentError))
            {
                ModelState.AddModelError(nameof(input.PaymentMethod), paymentError);
                SetPaymentConfigFlags();
                return View("Index", BuildViewModel(cart, input));
            }

            var customerId = GetCurrentCustomerId();

            var (orderId, orderError) = _orderService.InitOrder(
                input.ShippingName,
                input.ShippingPhone,
                input.ShippingAddress,
                cart,
                customerId,
                input.PaymentMethod,
                input.Note,
                input.VoucherCode,
                input.IdempotencyKey);

            if (orderId <= 0)
            {
                ModelState.AddModelError(string.Empty,
                    orderError ?? "Đặt hàng thất bại, vui lòng thử lại.");
                SetPaymentConfigFlags();
                return View("Index", BuildViewModel(cart, input));
            }

            // Đơn đã tạo (kể cả replay idempotent) → phiên checkout kết thúc,
            // lần GET sau sẽ sinh key mới cho đơn hàng tiếp theo.
            HttpContext.Session.Remove(CheckoutIdempotencySessionKey);

            RememberShippingAddress(input.ShippingAddress, customerId);

            if (customerId == 0)
            {
                _guestOrderService.SaveGuestOrder(orderId, input.ShippingPhone);
                HttpContext.Session.SetString("verified_phone", input.ShippingPhone);
            }

            var order = _orderService.GetOrder(orderId);
            var payableAmount = order?.FinalAmount ?? cart.Sum(i => i.TotalPrice);
            var isGuest = customerId == 0;
            // Idempotent replay: đơn đã tồn tại → rẽ nhánh theo PaymentMethod THỰC của đơn,
            // không theo input (retry có thể đổi phương thức nhưng không được tạo payment URL sai).
            var effectivePaymentMethod = order?.PaymentMethod ?? input.PaymentMethod;

            // Cổng online chỉ nhận số nguyên VND dương — tránh truncate/round âm thầm
            // khiến số tiền gửi gateway khác FinalAmount (callback sẽ fail amount-check).
            if (effectivePaymentMethod is OrderPaymentMethods.VnPay or OrderPaymentMethods.MoMo or OrderPaymentMethods.QrTransfer &&
                (payableAmount <= 0 || payableAmount != decimal.Truncate(payableAmount)))
            {
                ModelState.AddModelError(string.Empty, "Số tiền thanh toán online không hợp lệ. Vui lòng chọn phương thức khác.");
                SetPaymentConfigFlags();
                return View("Index", BuildViewModel(cart, input));
            }

            if (effectivePaymentMethod == OrderPaymentMethods.VnPay)
            {
                var returnUrl = Url.Action(nameof(VnPayReturn), "Checkout", null, Request.Scheme)
                    ?? $"{Request.Scheme}://{Request.Host}/Checkout/VnPayReturn";
                var ipnUrl = Url.Action(nameof(VnPayIpn), "Checkout", null, Request.Scheme)
                    ?? $"{Request.Scheme}://{Request.Host}/Checkout/VnPayIpn";

                var paymentUrl = _vnPayService.CreatePaymentUrl(
                    orderId,
                    payableAmount,
                    $"Thanh toan don hang TH{orderId:D6}",
                    GetClientIpAddress(),
                    returnUrl,
                    ipnUrl);

                _cartService.ClearCart();
                return Redirect(paymentUrl);
            }

            if (effectivePaymentMethod == OrderPaymentMethods.MoMo)
            {
                var redirectUrl = Url.Action(nameof(MoMoReturn), "Checkout", null, Request.Scheme)
                    ?? $"{Request.Scheme}://{Request.Host}/Checkout/MoMoReturn";
                var ipnUrl = Url.Action(nameof(MoMoIpn), "Checkout", null, Request.Scheme)
                    ?? $"{Request.Scheme}://{Request.Host}/Checkout/MoMoIpn";

                var momo = await _moMoService.CreatePaymentAsync(
                    orderId,
                    payableAmount,
                    $"Thanh toan TH{orderId:D6}",
                    redirectUrl,
                    ipnUrl,
                    cancellationToken);

                if (!momo.IsSuccess || string.IsNullOrWhiteSpace(momo.PayUrl))
                {
                    _orderService.MarkPaymentResult(orderId, 2, null, "MOMO", "CREATE_FAILED", null);
                    ModelState.AddModelError(string.Empty, momo.Message);
                    SetPaymentConfigFlags();
                    return View("Index", BuildViewModel(cart, input));
                }

                _cartService.ClearCart();
                return Redirect(momo.PayUrl);
            }

            if (effectivePaymentMethod == OrderPaymentMethods.QrTransfer)
            {
                var qr = _vietQrService.BuildPaymentInfo(new VietQrPaymentRequest
                {
                    OrderId = orderId,
                    Amount = payableAmount,
                    TransferContent = $"TH{orderId:D6}"
                });

                _cartService.ClearCart();
                return View("QrPayment", new QrPaymentViewModel
                {
                    OrderId = orderId,
                    OrderCode = qr.OrderCode,
                    QrImageUrl = qr.QrImageUrl,
                    BankId = qr.BankId,
                    BankName = qr.BankName,
                    AccountNumber = qr.AccountNumber,
                    AccountName = qr.AccountName,
                    Amount = qr.Amount,
                    TransferContent = qr.TransferContent,
                    IsGuest = isGuest
                });
            }

            _cartService.ClearCart();
            return RedirectToAction(nameof(Success), new { orderId, isGuest });
        }

        [HttpGet]
        public IActionResult Success(int orderId, bool isGuest = false)
        {
            var order = _orderService.GetOrder(orderId);
            if (order == null || !CanAccessOrder(order))
                return NotFound();

            var model = order.ToCheckoutSuccessViewModel(_orderService.GetOrderDetails(orderId));
            var hasCustomerId = order.CustomerId > 0 && GetCurrentCustomerId() == order.CustomerId;
            var isGuestOrder = isGuest || order.CustomerId <= 0 || !hasCustomerId;
            ViewBag.IsGuest = isGuestOrder;
            ViewBag.HasCustomerId = hasCustomerId;
            ViewBag.ShowRegisterPrompt = isGuestOrder;
            ViewBag.PaymentMessage = TempData["PaymentMessage"] as string;

            return View(model);
        }

        [HttpGet]
        public IActionResult QrPayment(int orderId, bool isGuest = false)
        {
            var order = _orderService.GetOrder(orderId);
            if (order == null || order.PaymentMethod != OrderPaymentMethods.QrTransfer || !CanAccessOrder(order))
                return NotFound();

            if (!_vietQrService.IsConfigured)
                return RedirectToAction(nameof(Success), new { orderId, isGuest });

            var qr = _vietQrService.BuildPaymentInfo(new VietQrPaymentRequest
            {
                OrderId = orderId,
                Amount = order.FinalAmount,
                TransferContent = $"TH{orderId:D6}"
            });

            return View(new QrPaymentViewModel
            {
                OrderId = orderId,
                OrderCode = qr.OrderCode,
                QrImageUrl = qr.QrImageUrl,
                BankId = qr.BankId,
                BankName = qr.BankName,
                AccountNumber = qr.AccountNumber,
                AccountName = qr.AccountName,
                Amount = qr.Amount,
                TransferContent = qr.TransferContent,
                IsGuest = isGuest
            });
        }

        [HttpGet]
        public IActionResult VnPayReturn()
        {
            var result = _vnPayService.ReadReturn(Request.Query);
            if (!result.IsValidSignature || !result.OrderId.HasValue)
            {
                TempData["PaymentMessage"] = result.Message;
                return RedirectToAction("Index", "Cart");
            }

            var order = _orderService.GetOrder(result.OrderId.Value);
            if (!TryValidateCallbackOrder(order, 2, result.IsSuccess ? result.Amount : null))
            {
                TempData["PaymentMessage"] = "Giao dịch thanh toán không hợp lệ hoặc số tiền không khớp. Vui lòng liên hệ cửa hàng.";
                return RedirectToAction("Index", "Cart");
            }

            var applied = _orderService.MarkPaymentResult(
                result.OrderId.Value,
                result.IsSuccess ? 1 : 2,
                result.TransactionNo,
                result.BankCode,
                result.ResponseCode,
                result.IsSuccess ? DateTime.Now : null);

            // Callback lặp sau khi đã ghi nhận → vẫn coi là thành công (idempotent)
            if (!applied && !(result.IsSuccess && order!.PaymentStatus == OrderPaymentStatuses.Paid))
            {
                TempData["PaymentMessage"] = "Không ghi nhận được kết quả thanh toán. Vui lòng liên hệ cửa hàng.";
                return RedirectToAction("Index", "Cart");
            }

            TempData["PaymentMessage"] = result.Message;
            return RedirectToAction(nameof(Success), new { orderId = result.OrderId.Value });
        }

        // IPN server-to-server của VNPay: không redirect, không antiforgery.
        // VNPay gửi GET với tham số vnp_* đã ký; theo tài liệu phải phản hồi JSON {RspCode, Message}.
        [HttpGet]
        [HttpPost]
        public IActionResult VnPayIpn()
        {
            var result = _vnPayService.ReadIpn(Request.Query);
            var rspCode = HandleVnPayIpn(result);
            // VNPay yêu cầu đúng key RspCode/Message (PascalCase) — tắt camelCase policy.
            return Json(new
            {
                RspCode = rspCode,
                Message = rspCode == "00" ? "Confirm Success" : "Giao dich khong hop le"
            }, new System.Text.Json.JsonSerializerOptions { PropertyNamingPolicy = null });
        }

        private string HandleVnPayIpn(VnPayReturnResult result)
        {
            // Chữ ký sai hoặc thiếu TxnRef → báo lỗi để VNPay retry sau.
            if (!result.IsValidSignature || !result.OrderId.HasValue)
            {
                _logger.LogWarning("VNPay IPN rejected: invalid signature or missing TxnRef (OrderId={OrderId})", result.OrderId);
                return "01";
            }

            var order = _orderService.GetOrder(result.OrderId.Value);
            if (!TryValidateCallbackOrder(order, 2, result.IsSuccess ? result.Amount : null))
            {
                _logger.LogWarning("VNPay IPN rejected: order validation failed (OrderId={OrderId}, Amount={Amount})", result.OrderId, result.Amount);
                return "01";
            }

            var applied = _orderService.MarkPaymentResult(
                result.OrderId.Value,
                result.IsSuccess ? 1 : 2,
                result.TransactionNo,
                result.BankCode,
                result.ResponseCode,
                result.IsSuccess ? DateTime.Now : null);

            if (!applied)
            {
                // Callback lặp/IPN+Return chạy song song: đơn đã Paid → coi như đã xử lý.
                // Ngược lại (ví dụ thất bại đến sau khi đã paid) → báo VNPay retry.
                return order!.PaymentStatus == OrderPaymentStatuses.Paid ? "00" : "01";
            }

            return "00";
        }

        [HttpGet]
        public IActionResult MoMoReturn()
        {
            var result = _moMoService.ReadReturn(Request.Query);
            return HandleMoMoCallback(result);
        }

        // IPN của MoMo: POST JSON body, không antiforgery (server-to-server).
        // Theo tài liệu MoMo: merchant phản hồi HTTP 204 No Content sau khi tiếp nhận.
        [HttpPost]
        public async Task<IActionResult> MoMoIpn()
        {
            string body;
            using (var reader = new StreamReader(Request.Body))
                body = await reader.ReadToEndAsync();

            MoMoIpnResult result;
            try
            {
                result = _moMoService.ReadIpnBody(body);
            }
            catch
            {
                result = new MoMoIpnResult { IsValidSignature = false, Message = "Invalid IPN payload" };
            }

            HandleMoMoCallback(result, silent: true);
            return StatusCode(204);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ApplyVoucher([FromBody] ApplyVoucherRequest req)
        {
            var result = _voucherService.Apply(req.Code, req.OrderAmount);
            return Json(new
            {
                success = result.Success,
                message = result.Message,
                discount = result.DiscountAmount
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult QuickRegister([FromBody] QuickRegisterRequest req)
        {
            if (string.IsNullOrWhiteSpace(req.Phone) || string.IsNullOrWhiteSpace(req.Password))
                return Json(new { success = false, message = "Số điện thoại và mật khẩu là bắt buộc." });

            var order = _orderService.GetOrder(req.OrderId);
            if (order == null)
                return Json(new { success = false, message = "Đơn hàng không tồn tại." });

            // Đăng ký nhanh chỉ cho phiên đã chứng minh sở hữu SĐT (đặt guest hoặc OTP lookup).
            var verifiedPhone = HttpContext.Session.GetString(VerifiedPhoneSessionKey);
            if (string.IsNullOrWhiteSpace(verifiedPhone) || !PhonesMatch(verifiedPhone, req.Phone))
                return Json(new { success = false, message = "Vui lòng xác thực số điện thoại trước khi tạo tài khoản." });

            if (!string.Equals(PhoneNumberHelper.NormalizeVietnameseMobile(order.ShippingPhone), PhoneNumberHelper.NormalizeVietnameseMobile(req.Phone), StringComparison.Ordinal))
                return Json(new { success = false, message = "Số điện thoại không khớp với đơn hàng." });

            req.Phone = PhoneNumberHelper.NormalizeVietnameseMobile(req.Phone);
            var customer = req.ToCustomer(order);
            if (!_accountService.Register(customer))
                return Json(new { success = false, message = "Số điện thoại đã tồn tại hoặc đăng ký thất bại." });

            _guestOrderService.MergeToCustomer(req.Phone, customer.Id);
            return Json(new { success = true, message = "Tài khoản đã được tạo thành công." });
        }

        private IActionResult HandleMoMoCallback(MoMoIpnResult result, bool silent = false)
        {
            if (!result.IsValidSignature || !result.OrderId.HasValue)
            {
                _logger.LogWarning("MoMo callback rejected: invalid signature or missing OrderId (OrderId={OrderId})", result.OrderId);
                if (!silent)
                {
                    TempData["PaymentMessage"] = result.Message;
                    return RedirectToAction("Index", "Cart");
                }
                return Ok();
            }

            var order = _orderService.GetOrder(result.OrderId.Value);
            if (!TryValidateCallbackOrder(order, 3, result.IsSuccess ? result.Amount : null))
            {
                _logger.LogWarning("MoMo callback rejected: order validation failed (OrderId={OrderId}, Amount={Amount})", result.OrderId, result.Amount);
                if (silent)
                    return Ok();
                TempData["PaymentMessage"] = "Giao dịch thanh toán không hợp lệ hoặc số tiền không khớp. Vui lòng liên hệ cửa hàng.";
                return RedirectToAction("Index", "Cart");
            }

            var applied = _orderService.MarkPaymentResult(
                result.OrderId.Value,
                result.IsSuccess ? 1 : 2,
                result.TransId.ToString(),
                "MOMO",
                result.IsSuccess ? "0" : "1",
                result.IsSuccess ? DateTime.Now : null);

            if (!applied && !(result.IsSuccess && order!.PaymentStatus == OrderPaymentStatuses.Paid))
            {
                if (silent)
                    return Ok();
                TempData["PaymentMessage"] = "Không ghi nhận được kết quả thanh toán. Vui lòng liên hệ cửa hàng.";
                return RedirectToAction("Index", "Cart");
            }

            if (silent)
                return Ok();

            TempData["PaymentMessage"] = result.Message;
            return RedirectToAction(nameof(Success), new { orderId = result.OrderId.Value });
        }

        // Kiểm tra callback hợp lệ: đơn tồn tại, chưa hủy, đúng cổng thanh toán,
        // và số tiền thực trả (khi thành công) phải khớp FinalAmount của đơn.
        private bool TryValidateCallbackOrder(SV22T1080045.Shop.DomainModels.Order? order, int expectedPaymentMethod, decimal? paidAmount)
        {
            if (order == null || order.IsDeleted || order.Status == OrderStatuses.Cancelled)
                return false;
            if (order.PaymentMethod != expectedPaymentMethod)
                return false;
            if (paidAmount.HasValue && paidAmount.Value != order.FinalAmount)
                return false;
            return true;
        }

        private bool IsPaymentMethodSupported(int method, out string error)
        {
            error = "";
            switch (method)
            {
                case 1:
                    return true;
                case 2 when _vnPayService.IsConfigured:
                    return true;
                case 2:
                    error = "VNPay chưa được cấu hình. Vui lòng chọn phương thức khác.";
                    return false;
                case 3 when _moMoService.IsConfigured:
                    return true;
                case 3:
                    error = "MoMo chưa được cấu hình. Vui lòng chọn phương thức khác.";
                    return false;
                case 4 when _vietQrService.IsConfigured:
                    return true;
                case 4:
                    error = "Chuyển khoản QR chưa được cấu hình tài khoản ngân hàng.";
                    return false;
                case OrderPaymentMethods.Partner:
                    // Đơn đối tác chỉ tạo từ khu quản trị — storefront không bao giờ nhận method này.
                    error = "Phương thức thanh toán không hợp lệ.";
                    return false;
                default:
                    error = "Phương thức thanh toán không hợp lệ.";
                    return false;
            }
        }

        private void SetPaymentConfigFlags()
        {
            ViewBag.VnPayConfigured = _vnPayService.IsConfigured;
            ViewBag.MoMoConfigured = _moMoService.IsConfigured;
            ViewBag.VietQrConfigured = _vietQrService.IsConfigured;
        }

        private CheckoutViewModel BuildViewModel(List<CartItem> cart, CheckoutInput input)
        {
            var model = new CheckoutViewModel
            {
                CartItems = cart.Select(i => new CartItemViewModel
                {
                    ProductID = i.ProductID,
                    ProductName = i.ProductName,
                    Photo = i.Photo,
                    Quantity = i.Quantity,
                    Price = i.Price
                }).ToList(),
                Input = input
            };

            if (!string.IsNullOrWhiteSpace(input.VoucherCode) && model.TotalAmount > 0)
            {
                var voucher = _voucherService.Apply(input.VoucherCode.Trim(), model.TotalAmount);
                if (voucher.Success)
                {
                    model.DiscountAmount = voucher.DiscountAmount;
                    input.VoucherCode = input.VoucherCode.Trim().ToUpperInvariant();
                }
            }

            return model;
        }

        private CheckoutInput BuildDefaultInput()
        {
            var customerId = GetCurrentCustomerId();
            var customer = customerId > 0 ? _accountService.GetCustomerById(customerId) : null;

            return new CheckoutInput
            {
                ShippingName = customer?.CustomerName ?? "",
                ShippingPhone = customer?.Phone ?? "",
                ShippingAddress = (!string.IsNullOrWhiteSpace(customer?.Address))
                    ? customer.Address
                    : GetRememberedShippingAddress(customerId)
            };
        }

        private string GetOrCreateCheckoutIdempotencyKey()
        {
            var key = HttpContext.Session.GetString(CheckoutIdempotencySessionKey);
            if (string.IsNullOrEmpty(key))
            {
                key = Guid.NewGuid().ToString("N");
                HttpContext.Session.SetString(CheckoutIdempotencySessionKey, key);
            }
            return key;
        }

        private int GetCurrentCustomerId()
        {
            var claim = User.FindFirst("CustomerId") ?? User.FindFirst(ClaimTypes.NameIdentifier);
            return claim != null && int.TryParse(claim.Value, out var id) ? id : 0;
        }

        // Quyền xem đơn sau checkout: chủ tài khoản, hoặc guest đã verify SĐT
        // (cùng cơ chế OrderTrackingController — verified_phone chỉ được set server-side
        // trong PlaceOrder sau khi đặt hàng thành công, không tin query string).
        private bool CanAccessOrder(SV22T1080045.Shop.DomainModels.Order order)
        {
            var customerId = GetCurrentCustomerId();
            if (customerId > 0 && order.CustomerId == customerId)
                return true;

            var verifiedPhone = HttpContext.Session.GetString(VerifiedPhoneSessionKey);
            if (string.IsNullOrWhiteSpace(verifiedPhone))
                return false;

            if (PhonesMatch(verifiedPhone, order.ShippingPhone))
                return true;

            return _guestOrderService.GetOrdersByPhone(verifiedPhone).Any(o => o.Id == order.Id);
        }

        private static bool PhonesMatch(string a, string? b)
        {
            return PhoneNumberHelper.NormalizeVietnameseMobile(a) == PhoneNumberHelper.NormalizeVietnameseMobile(b);
        }

        private string GetRememberedShippingAddress(int customerId)
            => HttpContext.Session.GetString(GetLastShippingAddressSessionKey(customerId)) ?? "";

        private void RememberShippingAddress(string address, int customerId)
        {
            if (!string.IsNullOrWhiteSpace(address))
                HttpContext.Session.SetString(GetLastShippingAddressSessionKey(customerId), address.Trim());
        }

        private static string GetLastShippingAddressSessionKey(int customerId)
            => $"{LastShippingAddressSessionKeyPrefix}{(customerId > 0 ? customerId.ToString() : "GUEST")}";

        private string GetClientIpAddress()
        {
            var forwarded = Request.Headers["X-Forwarded-For"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(forwarded))
                return forwarded.Split(',')[0].Trim();

            return HttpContext.Connection.RemoteIpAddress?.MapToIPv4().ToString() ?? "127.0.0.1";
        }
    }
}
