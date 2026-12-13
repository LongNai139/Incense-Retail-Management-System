using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using SV22T1080045.Shop.BusinessLayers;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DomainModels;
using SV22T1080045.Shop.Admin.Extensions;
using SV22T1080045.Shop.Admin.Extensions.FileLogger;
using SV22T1080045.Shop.Admin.Extensions.Authorizations;
using SV22T1080045.Shop.Abstractions;
using System.Globalization;
using System.Security.Claims;

CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("vi-VN");
CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("vi-VN");

var builder = WebApplication.CreateBuilder(args);

// Tắt Browser Link
builder.WebHost.UseSetting("Microsoft.AspNetCore.Diagnostics.BrowserLink.Enabled", "false");

// Cấu hình logging
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();
builder.Logging.SetMinimumLevel(LogLevel.Information);

// Thêm file logger provider
builder.Logging.AddProvider(new FileLoggerProvider(Directory.GetCurrentDirectory()));

builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();


var connectionString = builder.Configuration.GetConnectionString("ShopConnectionString");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings:ShopConnectionString chưa được cấu hình.");

var cookieSecurePolicy = builder.Environment.IsProduction()
    ? CookieSecurePolicy.Always
    : CookieSecurePolicy.SameAsRequest;

// Cookie antiforgery và DataProtection phải tách riêng theo ứng dụng:
// hai app chạy chung host localhost (7126/7127) nhưng cookie không phân biệt theo cổng.
builder.Services.AddAntiforgery(options =>
{
    options.Cookie.Name = "SV22T1080045_Shop_Admin_Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
});
// Key ring DataProtection (mã hóa auth/antiforgery cookie): Production phải trỏ
// DataProtection:KeyPath tới thư mục persistent được backup — nếu không, mỗi lần
// redeploy/đổi máy mọi phiên đăng nhập và token antiforgery đều mất hiệu lực.
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("TramHuongShop.Backoffice");
var dpKeyPath = builder.Configuration["DataProtection:KeyPath"];
if (!string.IsNullOrWhiteSpace(dpKeyPath))
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(dpKeyPath));

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.Name = "SV22T1080045_Shop_Admin_Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "SV22T1080045_Shop_Backoffice_Auth";
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = cookieSecurePolicy;
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = ValidateBackofficePrincipalAsync
        };
    });

builder.Services.AddDataLayers(connectionString);
builder.Services.AddBusinessLayers(builder.Configuration, builder.Environment);
builder.Services.AddHostedService<SV22T1080045.Shop.Admin.Services.PartnerEmailWorker>();
builder.Services.AddHealthChecks()
    .AddCheck<SV22T1080045.Shop.DataLayers.ShopDbHealthCheck>("database", tags: new[] { "ready" });

var app = builder.Build();

SeedStaffAccounts(app);

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Account/Error");
    app.UseHsts();
}

// Chỉ bật khi deploy sau reverse proxy và đã cấu hình KnownProxies/KnownNetworks.
if (app.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
{
    var forwarded = new ForwardedHeadersOptions
    {
        ForwardedHeaders = Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor |
                           Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto
    };
    foreach (var proxy in app.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? Array.Empty<string>())
        forwarded.KnownProxies.Add(System.Net.IPAddress.Parse(proxy));
    app.UseForwardedHeaders(forwarded);
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

var storefrontUrl = app.Configuration["AppHosts:StorefrontUrl"] ?? "https://localhost:7126";

app.MapHealthChecks("/health");
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.MapGet("/", (HttpContext context) =>
{
    var user = context.User;
    if (user.HasAnyPermission(PermissionConstants.ViewReport, PermissionConstants.ViewRevenue, PermissionConstants.ManageSystem))
        return Results.Redirect("/Management/Index");

    if (user.HasAnyPermission(PermissionConstants.ViewOrder))
        return Results.Redirect("/Staff/Orders");
    if (user.HasAnyPermission(PermissionConstants.ViewProduct))
        return Results.Redirect("/Staff/Products");
    if (user.HasAnyPermission(PermissionConstants.ViewCustomer))
        return Results.Redirect("/Staff/Customers");
    if (user.HasAnyPermission(PermissionConstants.ViewInventory))
        return Results.Redirect("/Warehouse/StockTransactions");
    if (user.HasAnyPermission(PermissionConstants.ViewDebt))
        return Results.Redirect("/Warehouse/CustomerDebts");

    return Results.Redirect(user.Identity?.IsAuthenticated == true ? "/Account/AccessDenied" : "/Account/Login");
});

app.MapGet("/Warehouse", () => Results.Redirect("/Warehouse/Index"));

app.MapGet("/Home", () => Results.Redirect(storefrontUrl.TrimEnd('/')));

app.MapControllers();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Account}/{action=Login}/{id?}");

app.Run();

static Task ValidateBackofficePrincipalAsync(CookieValidatePrincipalContext context)
{
    var user = context.Principal;
    if (user?.Identity?.IsAuthenticated != true)
        return Task.CompletedTask;

    var services = context.HttpContext.RequestServices;
    var accountService = services.GetRequiredService<IAccountService>();
    var permissionService = services.GetRequiredService<IPermissionService>();

    var customerId = user.GetUserId() ?? 0;
    if (customerId <= 0)
    {
        context.RejectPrincipal();
        return Task.CompletedTask;
    }

    var customer = accountService.GetCustomerById(customerId);
    var roleName = accountService.GetEffectiveRoleName(customer);
    if (customer == null || !accountService.IsBackofficeRole(roleName))
    {
        context.RejectPrincipal();
        return Task.CompletedTask;
    }

    var passwordStamp = AuthStamp.Create(customer.Password);
    var existingStamp = user.FindFirst(AuthStamp.ClaimType)?.Value;
    if (existingStamp != null && !string.Equals(existingStamp, passwordStamp, StringComparison.Ordinal))
    {
        context.RejectPrincipal();
        return Task.CompletedTask;
    }

    var permissionCodes = permissionService.GetUserPermissionCodes(customer.Id);
    var expectedFingerprint = AuthorizationExtensions.ComputeAuthFingerprint(customer, roleName, permissionCodes);
    var actualFingerprint = user.FindFirst(AuthorizationExtensions.AuthFingerprintClaimType)?.Value;
    if (string.Equals(actualFingerprint, expectedFingerprint, StringComparison.Ordinal) &&
        string.Equals(existingStamp, passwordStamp, StringComparison.Ordinal))
        return Task.CompletedTask;

    var claims = AuthorizationExtensions.BuildBackofficeClaims(customer, roleName, permissionCodes);
    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
    context.ReplacePrincipal(new ClaimsPrincipal(identity));
    context.ShouldRenew = true;
    return Task.CompletedTask;
}

static void SeedStaffAccounts(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    try
    {
        var seed = scope.ServiceProvider.GetRequiredService<IStartupSeedService>();
        seed.SeedStaffAccounts();
        seed.UpgradeLegacyPlaintextPasswords();
    }
    catch
    {
        // Database có thể đang offline lúc khởi động.
    }
}
