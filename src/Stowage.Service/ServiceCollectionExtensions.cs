using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Stowage.Core.Execution;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Settings;
using Stowage.Core.Torrents;
using Stowage.Service.Configuration;
using Stowage.Service.FileSystem;
using Stowage.Service.Storage;
using Stowage.Service.Transmission;

namespace Stowage.Service {
    public static class ServiceCollectionExtensions {
        static readonly TimeSpan TransmissionTimeout = TimeSpan.FromSeconds(30);

        public static IServiceCollection AddStowageInfrastructure(
            this IServiceCollection services,
            IConfiguration configuration) {
            services.AddSingleton<IConfigureOptions<StowageOptions>>(new StowageOptionsConfigurator(configuration));
            services.AddSingleton<IValidateOptions<StowageOptions>, StowageOptionsValidator>();
            services.AddOptions<StowageOptions>().ValidateOnStart();
            services.AddSingleton(TimeProvider.System);

            services.AddDbContext<StowageDbContext>((provider, builder) => {
                StowageOptions options = provider.GetRequiredService<IOptions<StowageOptions>>().Value;
                string path = Path.Combine(options.StateDir, "stowage.db");
                builder.UseSqlite($"Data Source={path};Default Timeout=30");
            });
            services.AddScoped<IPlacementRepository, PlacementRepository>();
            services.AddScoped<ISettingsRepository, SettingsRepository>();
            services.AddScoped<IJournalRepository, JournalRepository>();
            services.AddHostedService<DatabaseMigrator>();

            services.AddSingleton<TransmissionSessionState>();
            services.AddHttpClient<ITransmissionClient, TransmissionRpcClient>(client => client.Timeout = TransmissionTimeout)
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

            services.AddSingleton<ILibraryFileSystem, PhysicalLibraryFileSystem>();
            return services;
        }
    }
}
