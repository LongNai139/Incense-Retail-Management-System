using Microsoft.Extensions.DependencyInjection;
using SV22T1080045.Shop.BusinessLayers.Interfaces;

namespace SV22T1080045.Shop.Admin.Services
{
    /// <summary>
    /// Worker nền gửi email thông báo Partner (Phase 8).
    /// Poll định kỳ DispatchDueAsync; claim atomic tại DB nên nhiều instance
    /// worker cũng không gửi trùng. Tắt bằng Email:Worker:Enabled=false.
    /// Lỗi một email không làm crash worker; lỗi DB chỉ log và thử lại chu kỳ sau.
    /// </summary>
    public class PartnerEmailWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<PartnerEmailWorker> _logger;

        public PartnerEmailWorker(IServiceScopeFactory scopeFactory,
            IConfiguration configuration, ILogger<PartnerEmailWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _configuration = configuration;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_configuration.GetValue("Email:Worker:Enabled", true))
            {
                _logger.LogInformation("PartnerEmailWorker bị tắt bởi cấu hình Email:Worker:Enabled.");
                return;
            }

            var interval = TimeSpan.FromSeconds(
                Math.Clamp(_configuration.GetValue("Email:Worker:IntervalSeconds", 30), 5, 3600));
            var batchSize = Math.Clamp(_configuration.GetValue("Email:Worker:BatchSize", 20), 1, 200);
            _logger.LogInformation("PartnerEmailWorker khởi động — chu kỳ {Interval}s, batch {Batch}.",
                interval.TotalSeconds, batchSize);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var dispatch = scope.ServiceProvider.GetRequiredService<IPartnerEmailDispatchService>();
                    var sent = await dispatch.DispatchDueAsync(batchSize, stoppingToken);
                    if (sent > 0)
                        _logger.LogInformation("PartnerEmailWorker đã xử lý {Count} email.", sent);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "PartnerEmailWorker lỗi trong chu kỳ — thử lại sau.");
                }

                try
                {
                    await Task.Delay(interval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
    }
}
