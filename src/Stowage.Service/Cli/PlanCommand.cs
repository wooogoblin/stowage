using Stowage.Core;
using Stowage.Core.Facades;
using Stowage.Core.Facades.Models;
using Stowage.Core.Planning;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Service.Cli {
    public static class PlanCommand {
        const int TransmissionUnavailableExitCode = 2;

        public static async Task<int> RunAsync(string[] args) {
            HostApplicationBuilder builder = Host.CreateApplicationBuilder(args);
            builder.Configuration.AddEnvironmentVariables("STOWAGE_");
            builder.Logging.SetMinimumLevel(LogLevel.Warning);
            builder.Services.AddStowageCore();
            builder.Services.AddStowageInfrastructure(builder.Configuration);
            using IHost host = builder.Build();
            await host.StartAsync();
            try {
                await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
                IReadOnlyList<TorrentPlanDto> plans = await scope.ServiceProvider
                    .GetRequiredService<PreviewFacade>()
                    .PlanAllAsync(CancellationToken.None);
                Print(plans, Console.Out);
                return 0;
            } catch(TransmissionException ex) {
                await Console.Error.WriteLineAsync(ex.Message);
                return TransmissionUnavailableExitCode;
            } finally {
                await host.StopAsync();
            }
        }

        public static void Print(IReadOnlyList<TorrentPlanDto> plans, TextWriter writer) {
            foreach(TorrentPlanDto torrentPlan in plans) {
                string category = torrentPlan.CategoryName ?? "no category";
                writer.WriteLine($"{torrentPlan.TorrentName} → {category} ({EnglishTexts.Format(torrentPlan.Preview.Classification.Reason)})");
                PlacementPlan? plan = torrentPlan.Preview.Plan;
                if(plan == null) {
                    continue;
                }

                if(plan.Error != null) {
                    writer.WriteLine($"  error: {EnglishTexts.Format(plan.Error)}");
                }

                foreach(PlannedFile file in plan.Files) {
                    writer.WriteLine($"  {file.Source} → {file.Destination}");
                }

                foreach(SkippedFile skipped in plan.SkippedFiles) {
                    string detail = skipped.Detail == null ? "" : $": {EnglishTexts.Format(skipped.Detail)}";
                    writer.WriteLine($"  skipped {skipped.Path} ({skipped.Reason}{detail})");
                }

                if(plan.Warning != null) {
                    writer.WriteLine($"  warning: {EnglishTexts.Format(plan.Warning)}");
                }
            }
        }
    }
}
