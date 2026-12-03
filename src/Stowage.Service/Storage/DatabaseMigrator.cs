using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Stowage.Service.Configuration;

namespace Stowage.Service.Storage {
    public class DatabaseMigrator(IServiceScopeFactory scopeFactory, IOptions<StowageOptions> options) : IHostedService {
        public async Task StartAsync(CancellationToken cancellationToken) {
            Directory.CreateDirectory(options.Value.StateDir);
            await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<StowageDbContext>().Database.MigrateAsync(cancellationToken);
        }

        public Task StopAsync(CancellationToken cancellationToken) {
            return Task.CompletedTask;
        }
    }
}
