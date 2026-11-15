using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using SV22T1080045.Shop.BusinessLayers;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.BusinessLayers.Services;
using System.Reflection;

namespace SV22T1080045.Shop.Tests.BusinessLayers
{
    /// <summary>
    /// Kiểm tra chính sách đăng ký ISmsService: fail-safe Sandbox và
    /// fail-fast khi thiếu credentials ngoài Development.
    /// </summary>
    public class SmsServiceRegistrationTests
    {
        private sealed class FakeHostEnvironment : IHostEnvironment
        {
            public FakeHostEnvironment(string environmentName) => EnvironmentName = environmentName;
            public string EnvironmentName { get; set; }
            public string ApplicationName { get; set; } = "Tests";
            public string ContentRootPath { get; set; } = ".";
            public IFileProvider ContentRootFileProvider { get; set; } = new PhysicalFileProvider(Path.GetTempPath());
        }

        private static ServiceCollection BuildServices(Dictionary<string, string?> smsConfig, string environmentName)
        {
            var services = new ServiceCollection();
            var env = new FakeHostEnvironment(environmentName);
            services.AddSingleton<IHostEnvironment>(env);
            var config = new ConfigurationBuilder().AddInMemoryCollection(smsConfig).Build();
            services.AddBusinessLayers(config, env);
            return services;
        }

        private static ISmsService Resolve(Dictionary<string, string?> smsConfig, string environmentName)
        {
            var provider = BuildServices(smsConfig, environmentName).BuildServiceProvider();
            return provider.GetRequiredService<ISmsService>();
        }

        private static bool GetSandboxFlag(ISmsService sms)
        {
            var field = typeof(EsmsSmsService).GetField("_sandbox", BindingFlags.NonPublic | BindingFlags.Instance);
            return field != null && (bool)(field.GetValue(sms) ?? false);
        }

        private static Dictionary<string, string?> WithKeys(Dictionary<string, string?> extra)
        {
            var dict = new Dictionary<string, string?>
            {
                ["Sms:ApiKey"] = "test-api-key",
                ["Sms:SecretKey"] = "test-secret-key"
            };
            foreach (var kv in extra) dict[kv.Key] = kv.Value;
            return dict;
        }

        [Fact]
        public void Development_WithoutCredentials_UsesFakeSmsService()
        {
            var sms = Resolve(new Dictionary<string, string?>(), Environments.Development);
            Assert.IsType<FakeSmsService>(sms);
        }

        [Theory]
        [InlineData("Production")]
        [InlineData("Staging")]
        public void NonDevelopment_WithoutCredentials_FailsFast(string environmentName)
        {
            Assert.Throws<InvalidOperationException>(() =>
                BuildServices(new Dictionary<string, string?>(), environmentName));
        }

        [Fact]
        public void NonDevelopment_WithCredentials_RegistersEsmsSmsService()
        {
            var sms = Resolve(WithKeys(new Dictionary<string, string?>()), Environments.Production);
            Assert.IsType<EsmsSmsService>(sms);
        }

        [Theory]
        // Chỉ "0" tường minh mới là SMS thật; mọi giá trị khác → Sandbox.
        [InlineData(null, true)]
        [InlineData("", true)]
        [InlineData("1", true)]
        [InlineData("yes", true)]
        [InlineData("bogus", true)]
        [InlineData("0", false)]
        public void Sandbox_DefaultsToSafe_OnlyExplicitZeroEnablesRealSms(string? sandboxValue, bool expectedSandbox)
        {
            var config = WithKeys(new Dictionary<string, string?>());
            if (sandboxValue != null) config["Sms:Sandbox"] = sandboxValue;

            var sms = Resolve(config, Environments.Production);
            Assert.Equal(expectedSandbox, GetSandboxFlag(sms));
        }
    }
}
