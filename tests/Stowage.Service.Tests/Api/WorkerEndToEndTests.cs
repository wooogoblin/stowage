using System.Net.Http.Json;
using System.Text.Json;
using Moq;
using Stowage.Core;
using Stowage.Core.Settings;
using Stowage.Core.Torrents;

namespace Stowage.Service.Tests.Api {
    [TestFixture]
    public class WorkerEndToEndTests {
        const string TorrentName = "Severance.S02E03.1080p.WEB-DL";
        const string FileName = "Severance.S02E03.1080p.WEB-DL.mkv";

        [Test]
        public async Task Worker_AutomaticModeAndScanRequest_HardlinksFileAndMarksPlacementDone_Test() {
            using StowageFactory factory = new(keepWorker: true);
            string source = Path.Combine(factory.DataRoot, "Downloads", TorrentName, FileName);
            Directory.CreateDirectory(Path.GetDirectoryName(source)!);
            File.WriteAllText(source, "episode-data");
            factory.Transmission
                .Setup(t => t.GetTorrentsAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new TorrentSnapshot([
                    new TorrentDto(
                        12,
                        "9f3c1d2e4b5a69788796a5b4c3d2e1f001122334",
                        TorrentName,
                        "/downloads",
                        TorrentStatus.Seeding,
                        1,
                        1,
                        new DateTimeOffset(2026, 11, 20, 18, 30, 0, TimeSpan.Zero),
                        new DateTimeOffset(2026, 11, 20, 20, 0, 0, TimeSpan.Zero),
                        0.5,
                        [],
                        [],
                        [new TorrentFileDto($"{TorrentName}/{FileName}", 12, 12, true)])
                ], []));
            factory.Transmission
                .Setup(t => t.GetVersionAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync("4.0.6");
            using HttpClient client = factory.CreateStowageClient();
            await client.PostAsJsonAsync("/api/auth/login", new { password = StowageFactory.AdminPassword });
            StowageSettings initial = (await client.GetFromJsonAsync<StowageSettings>("/api/settings", StowageJson.Options))!;
            await client.PutAsJsonAsync(
                "/api/settings",
                initial with {
                    Mode = ProcessingMode.Automatic,
                    Categories = initial.Categories.Select(c => c.Name == "TV Shows" ? c with { Destination = "VIDEO/Series" } : c).ToList()
                },
                StowageJson.Options);
            Directory.CreateDirectory(Path.Combine(factory.DataRoot, "VIDEO", "Series"));
            await client.PostAsync("/api/scan", null);

            JsonElement placement = default;
            DateTime deadline = DateTime.UtcNow.AddSeconds(30);
            while(DateTime.UtcNow < deadline) {
                JsonElement list = (await client.GetFromJsonAsync<JsonElement>("/api/placements"));
                if(list.GetArrayLength() == 1 && list[0].GetProperty("status").GetString() == "Done") {
                    placement = list[0];
                    break;
                }

                await Task.Delay(100);
            }

            string destination = Path.Combine(factory.DataRoot, "VIDEO", "Series", "Severance", "Season 02", FileName);
            Assert.That(placement.ValueKind, Is.EqualTo(JsonValueKind.Object), "Placement did not reach status Done");
            Assert.That(placement.GetProperty("categoryName").GetString(), Is.EqualTo("TV Shows"));
            Assert.That(File.ReadAllText(destination), Is.EqualTo("episode-data"));
            File.AppendAllText(source, "-tail");
            Assert.That(File.ReadAllText(destination), Is.EqualTo("episode-data-tail"));
            JsonElement status = (await client.GetFromJsonAsync<JsonElement>("/api/status"));
            Assert.That(status.GetProperty("transmission").GetProperty("connected").GetBoolean(), Is.True);
            Assert.That(status.GetProperty("transmission").GetProperty("version").GetString(), Is.EqualTo("4.0.6"));
        }
    }
}
