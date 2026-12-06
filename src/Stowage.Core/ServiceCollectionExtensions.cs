using Microsoft.Extensions.DependencyInjection;
using Stowage.Core.Classification;
using Stowage.Core.Execution;
using Stowage.Core.Facades;
using Stowage.Core.Planning;
using Stowage.Core.Processing;
using Stowage.Core.Settings;

namespace Stowage.Core {
    public static class ServiceCollectionExtensions {
        public static IServiceCollection AddStowageCore(this IServiceCollection services) {
            services.AddSingleton<PlacementCommandQueue>();
            services.AddSingleton<ScanState>();
            services.AddSingleton<SettingsWriteLock>();

            services.AddScoped<TorrentClassifier>();
            services.AddScoped<PlacementPlanner>();
            services.AddScoped<PlacementExecutor>();
            services.AddScoped<PlacementProcessor>();
            services.AddScoped<PlacementCommandProcessor>();
            services.AddScoped<ScanProcessor>();

            services.AddScoped<PlacementFacade>();
            services.AddScoped<SettingsFacade>();
            services.AddScoped<PreviewFacade>();
            services.AddScoped<DiagnosticsFacade>();
            services.AddScoped<JournalFacade>();
            services.AddScoped<StatusFacade>();
            return services;
        }
    }
}
