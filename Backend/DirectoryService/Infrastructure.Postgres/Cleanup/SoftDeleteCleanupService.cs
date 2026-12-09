using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Postgres.Cleanup
{
    internal partial class SoftDeleteCleanupService : BackgroundService
    {
        private readonly IOptions<SoftDeleteCleanupOptions> _options;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<SoftDeleteCleanupService> _logger;

        public SoftDeleteCleanupService(IOptions<SoftDeleteCleanupOptions> options, IServiceScopeFactory scopeFactory, ILogger<SoftDeleteCleanupService> logger)
        {
            _options = options;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (_options.Value.Enabled)
            {
                using var timer = new PeriodicTimer(_options.Value.Interval);

                do
                {
                    try
                    {

                        await using var scope = _scopeFactory.CreateAsyncScope();
                        var softDeleteCleaner = scope.ServiceProvider.GetRequiredService<SoftDeleteCleaner>();
                        await softDeleteCleaner.CleanupAsync(stoppingToken);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                    {
                        break;
                    }
                    catch (Exception ex)
                    {
                        LogCleanupFailed(ex);
                    }
                }
                while (await timer.WaitForNextTickAsync(stoppingToken));
            }
        }

        [LoggerMessage(Level = LogLevel.Error, Message = "Soft delete cleanup failed")]
        private partial void LogCleanupFailed(Exception ex);
    }
}
