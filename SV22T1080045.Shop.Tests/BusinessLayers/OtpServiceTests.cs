using Microsoft.Extensions.Caching.Memory;
using SV22T1080045.Shop.Abstractions.Interfaces;
using SV22T1080045.Shop.Abstractions.Models;
using SV22T1080045.Shop.BusinessLayers.Interfaces;
using SV22T1080045.Shop.BusinessLayers.Services;

namespace SV22T1080045.Shop.Tests.BusinessLayers
{
    public class OtpServiceTests
    {
        private const string Phone = "0901234567";

        private sealed class FakePhoneOtpDAL : IPhoneOtpDAL
        {
            public int GenerateCalls;
            public int InvalidateCalls;
            public bool GenerateReturnsNull;

            public string? Generate(string phone, string purpose)
            {
                GenerateCalls++;
                return GenerateReturnsNull ? null : "123456";
            }

            public bool Verify(string phone, string purpose, string code) => false;

            public void Invalidate(string phone, string purpose) => InvalidateCalls++;

            public void CleanupExpired() { }
        }

        private sealed class FakeSmsService : ISmsService
        {
            public bool Result = true;

            public Task<bool> Send(string phone, string message) => Task.FromResult(Result);
        }

        private static (OtpService Service, FakePhoneOtpDAL Dal, FakeSmsService Sms, MemoryCache Cache) Create()
        {
            var dal = new FakePhoneOtpDAL();
            var sms = new FakeSmsService();
            var cache = new MemoryCache(new MemoryCacheOptions());
            return (new OtpService(dal, sms, cache), dal, sms, cache);
        }

        [Fact]
        public async Task Send_SmsFails_InvalidatesGeneratedOtp()
        {
            var (service, dal, sms, _) = Create();
            sms.Result = false;

            var ok = await service.Send(Phone, OtpPurpose.Register);

            Assert.False(ok);
            Assert.Equal(1, dal.GenerateCalls);
            Assert.Equal(1, dal.InvalidateCalls);
        }

        [Fact]
        public async Task Send_SmsSucceeds_KeepsOtp()
        {
            var (service, dal, sms, _) = Create();
            sms.Result = true;

            var ok = await service.Send(Phone, OtpPurpose.Register);

            Assert.True(ok);
            Assert.Equal(1, dal.GenerateCalls);
            Assert.Equal(0, dal.InvalidateCalls);
        }

        [Fact]
        public async Task Send_CooldownBlocked_DoesNotConsumeQuotaOrInvalidate()
        {
            var (service, dal, sms, _) = Create();
            dal.GenerateReturnsNull = true;

            var ok = await service.Send(Phone, OtpPurpose.Register);

            Assert.False(ok);
            Assert.Equal(0, dal.InvalidateCalls);
        }

        [Fact]
        public async Task Send_QuotaExceeded_InvalidatesOtpAndSkipsSms()
        {
            var (service, dal, sms, cache) = Create();
            // Giả lập đã gửi 5 mã trong giờ hiện tại → chạm hạn mức.
            cache.Set($"otp_send_hour_{Phone}", 5, TimeSpan.FromHours(1));

            var ok = await service.Send(Phone, OtpPurpose.Register);

            Assert.False(ok);
            Assert.Equal(1, dal.GenerateCalls);
            Assert.Equal(1, dal.InvalidateCalls);
        }
    }
}
