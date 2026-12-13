using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using SV22T1080045.Shop.BusinessLayers;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.Payments;
using SV22T1080045.Shop.Abstractions;
using System.Security.Claims;

CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("vi-VN");
CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("vi-VN");

var builder = WebApplication.CreateBuilder(args);

// csproj đặt GenerateAssemblyInfo=false nên attribute UserSecretsId không được sinh ra;
// AddUserSecrets mặc định của host không tìm thấy ID và bỏ qua User Secrets.
// Nạp tường minh theo ID trong csproj, chèn trước env vars để giữ đúng thứ tự ưu tiên
// (appsettings → appsettings.{Env} → User Secrets → biến môi trường → command-line).
// Chỉ Development: Production không có file secrets trên máy chủ.
if (builder.Environment.IsDevelopment())
{
    builder.Configuration.AddUserSecrets("c46d367a-32c6-44a6-a5d3-072130aafca2");
    var sources = builder.Configuration.Sources;
    var secretsSource = sources[sources.Count - 1];
    sources.RemoveAt(sources.Count - 1);
    // Chèn ngay sau nguồn JSON cuối (appsettings.{Env}.json) = trước env vars/cmdline.
    var insertAt = 0;
    for (var i = 0; i < sources.Count; i++)
        if (sources[i].GetType().Name.Contains("Json"))
            insertAt = i + 1;
    sources.Insert(insertAt, secretsSource);
}

builder.Services.AddControllersWithViews();
builder.Services.AddHttpContextAccessor();
builder.Services.AddShopPayments(builder.Configuration);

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
    options.Cookie.Name = "SV22T1080045_Shop_Web_Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
});
// Key ring DataProtection (mã hóa auth/antiforgery cookie): Production phải trỏ
// DataProtection:KeyPath tới thư mục persistent được backup — nếu không, mỗi lần
// redeploy/đổi máy mọi phiên đăng nhập và token antiforgery đều mất hiệu lực.
var dataProtection = builder.Services.AddDataProtection().SetApplicationName("TramHuongShop.Storefront");
var dpKeyPath = builder.Configuration["DataProtection:KeyPath"];
if (!string.IsNullOrWhiteSpace(dpKeyPath))
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(dpKeyPath));

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.Name = "SV22T1080045_Shop_Web_Session";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = cookieSecurePolicy;
});

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.Cookie.Name = "SV22T1080045_Shop_Customer_Auth";
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromDays(30);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = cookieSecurePolicy;
        options.Events = new CookieAuthenticationEvents
        {
            OnValidatePrincipal = ValidateCustomerPrincipalAsync
        };
    });

builder.Services.AddDataLayers(connectionString);
builder.Services.AddBusinessLayers(builder.Configuration, builder.Environment);
builder.Services.AddHealthChecks()
    .AddCheck<SV22T1080045.Shop.DataLayers.ShopDbHealthCheck>("database", tags: new[] { "ready" });

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    try
    {
        scope.ServiceProvider.GetRequiredService<IStartupSeedService>().UpgradeLegacyPlaintextPasswords();
    }
    catch
    {
        // Database có thể đang offline lúc khởi động.
    }
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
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

app.MapHealthChecks("/health");
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

app.MapControllerRoute(
    name: "tracuu",
    pattern: "tra-cuu-don-hang",
    defaults: new { controller = "OrderLookup", action = "Index" });

app.MapControllerRoute(
    name: "myorders",
    pattern: "don-hang-cua-toi",
    defaults: new { controller = "MyOrders", action = "Index" });

app.MapControllerRoute(
    name: "orderTrack",
    pattern: "don-hang/theo-doi/{id:int}",
    defaults: new { controller = "OrderTracking", action = "Detail" });

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

static Task ValidateCustomerPrincipalAsync(CookieValidatePrincipalContext context)
{
    var user = context.Principal;
    if (user?.Identity?.IsAuthenticated != true)
        return Task.CompletedTask;

    var services = context.HttpContext.RequestServices;
    var accountService = services.GetRequiredService<IAccountService>();

    var idClaim = user.FindFirst("CustomerId") ?? user.FindFirst(ClaimTypes.NameIdentifier);
    if (idClaim == null || !int.TryParse(idClaim.Value, out var customerId) || customerId <= 0)
    {
        context.RejectPrincipal();
        return Task.CompletedTask;
    }

    var customer = accountService.GetCustomerById(customerId);
    if (customer == null)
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

    var roleName = accountService.GetEffectiveRoleName(customer) ?? customer.Role;
    var claimsCurrent =
        string.Equals(user.FindFirst(ClaimTypes.Role)?.Value, roleName, StringComparison.OrdinalIgnoreCase) &&
        string.Equals(user.FindFirst(ClaimTypes.Name)?.Value, customer.CustomerName, StringComparison.Ordinal) &&
        string.Equals(user.FindFirst(ClaimTypes.MobilePhone)?.Value, customer.Phone, StringComparison.Ordinal) &&
        string.Equals(existingStamp, passwordStamp, StringComparison.Ordinal);

    if (claimsCurrent)
        return Task.CompletedTask;

    var claims = new List<Claim>
    {
        new Claim(ClaimTypes.NameIdentifier, customer.Id.ToString()),
        new Claim(ClaimTypes.Name, customer.CustomerName),
        new Claim(ClaimTypes.MobilePhone, customer.Phone),
        new Claim("CustomerId", customer.Id.ToString()),
        new Claim(ClaimTypes.Role, roleName),
        new Claim("RoleId", customer.RoleId?.ToString() ?? string.Empty),
        new Claim(AuthStamp.ClaimType, passwordStamp)
    };

    var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
    context.ReplacePrincipal(new ClaimsPrincipal(identity));
    context.ShouldRenew = true;
    return Task.CompletedTask;
}
