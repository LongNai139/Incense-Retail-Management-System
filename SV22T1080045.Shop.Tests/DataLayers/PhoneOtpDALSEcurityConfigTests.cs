using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using SV22T1080045.Shop.DataLayers;
using SV22T1080045.Shop.DataLayers.Implements;

namespace SV22T1080045.Shop.Tests.DataLayers
{
    /// <summary>
    /// Kiểm tra cấu hình khóa HMAC của PhoneOtpDAL — không chạm database
    /// (chỉ dựng DbContext options, ctor DAL không kết nối).
    /// </summary>
    public class PhoneOtpDALSEcurityConfigTests
    {
        private sealed class FakeHostEnvironment : IHostEnvironment
        {
            public FakeHostEnvironment(string environmentName) => EnvironmentName = environmentName;
            public string EnvironmentName { get; set; }
            public string ApplicationName { get; set; } = "Tests";
            public string ContentRootPath { get; set; } = ".";
            public IFileProvider ContentRootFileProvider { get; set; } = new PhysicalFileProvider(Path.GetTempPath());
        }

        private static PhoneOtpDAL CreateDal(string? hmacKey, string environmentName)
        {
            var options = new DbContextOptionsBuilder<ShopDbContext>()
                .UseSqlServer("Server=.;Database=Unused;Trusted_Connection=True")
                .Options;
            var config = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Otp:HmacKey"] = hmacKey
                })
                .Build();
            return new PhoneOtpDAL(new ShopDbContext(options), config, new FakeHostEnvironment(environmentName));
        }

        private const string StrongKey = "0123456789abcdef0123456789abcdef"; // 32 byte

        [Fact]
        public void Ctor_Production_WithoutKey_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => CreateDal(null, Environments.Production));
            Assert.Throws<InvalidOperationException>(() => CreateDal("", Environments.Production));
            Assert.Throws<InvalidOperationException>(() => CreateDal("   ", Environments.Production));
        }

        [Fact]
        public void Ctor_Production_WithWeakKey_Throws()
        {
            Assert.Throws<InvalidOperationException>(() => CreateDal("too-short", Environments.Production));
            Assert.Throws<InvalidOperationException>(() => CreateDal("1234567890123456789012345678901", Environments.Production)); // 31 byte
        }

        [Fact]
        public void Ctor_Production_WithStrongKey_Succeeds()
        {
            var dal = CreateDal(StrongKey, Environments.Production);
            Assert.NotNull(dal);
        }

        [Fact]
        public void Ctor_Development_WithoutKey_Succeeds()
        {
            // Dev cho phép fallback SHA256 để tiện phát triển/test.
            var dal = CreateDal(null, Environments.Development);
            Assert.NotNull(dal);
        }

        [Fact]
        public void Ctor_Development_WithWeakKey_Throws()
        {
            // Khóa yếu là cấu hình sai — fail-fast ở mọi môi trường.
            Assert.Throws<InvalidOperationException>(() => CreateDal("weak", Environments.Development));
        }

        [Fact]
        public void Ctor_NonDevelopmentNonProduction_WithoutKey_Throws()
        {
            // Mọi môi trường không phải Development đều bắt buộc khóa.
            Assert.Throws<InvalidOperationException>(() => CreateDal(null, "Staging"));
        }
    }
}
