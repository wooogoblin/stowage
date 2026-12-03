using Stowage.Core.Processing;
using Stowage.Core.Settings;

namespace Stowage.Service.Workers {
    public class StowageWorker(
        IServiceScopeFactory scopeFactory,
        PlacementCommandQueue queue,
        ScanState scanState,
        TimeProvider timeProvider,
        ILogger<StowageWorker> logger) : BackgroundService {
        static readonly TimeSpan FailureDelay = TimeSpan.FromSeconds(60);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
            while(!stoppingToken.IsCancellationRequested) {
                TimeSpan delay;
                try {
                    await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<ScanProcessor>().RunAsync(stoppingToken);
                    StowageSettings settings = await scope.ServiceProvider
                        .GetRequiredService<ISettingsRepository>()
                        .GetAsync(stoppingToken);
                    delay = TimeSpan.FromSeconds(settings.PollIntervalSeconds);
                } catch(Exception ex) when(ex is not OperationCanceledException) {
                    logger.LogError(ex, "Проход завершился ошибкой");
                    delay = FailureDelay;
                }

                scanState.NextScanAt = timeProvider.GetUtcNow() + delay;
                await queue.WaitAsync(delay, stoppingToken);
            }
        }
    }
}
