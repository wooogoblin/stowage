using Stowage.Core.Classification;
using Stowage.Core.Facades.Models;
using Stowage.Core.Planning;
using Stowage.Core.Settings;
using Stowage.Service.Cli;

namespace Stowage.Service.Tests.Cli {
    [TestFixture]
    public class PlanCommandTests {
        static readonly Guid SeriesId = Guid.Parse("2cb9e854-07db-4a67-9a51-590cc4cbef8b");

        [Test]
        public void Print_PlansWithFilesSkippedAndErrors_WritesBlockPerTorrent_Test() {
            PlacementPlan planned = new(
                SeriesId,
                "VIDEO/Series",
                [
                    new PlannedFile(
                        "VIDEO/Downloads/Severance.S02E03.1080p.WEB-DL/Severance.S02E03.mkv",
                        "VIDEO/Series/Severance/Season 02/Severance.S02E03.mkv",
                        FileAction.Hardlink,
                        2147483648)
                ],
                [new SkippedFile("Severance.S02E03.1080p.WEB-DL/RARBG.txt", SkipReason.Extra, null)],
                true,
                null,
                null);
            PlacementPlan failed = new(Guid.NewGuid(), "", [], [], false, "Для категории не указана папка назначения.", null);
            List<TorrentPlanDto> plans = [
                new TorrentPlanDto(
                    "Severance.S02E03.1080p.WEB-DL",
                    "Сериалы",
                    new PreviewResultDto(
                        new ClassificationResult(SeriesId, "Сериал по номеру сезона", "Правило «Сериал по номеру сезона»"),
                        planned)),
                new TorrentPlanDto(
                    "Unknown.Mix",
                    null,
                    new PreviewResultDto(new ClassificationResult(null, null, "Ни одно правило не подошло"), null)),
                new TorrentPlanDto(
                    "Dune.Part.Two.2024.2160p",
                    "Фильмы",
                    new PreviewResultDto(new ClassificationResult(Guid.NewGuid(), "Фильм", "Правило «Фильм»"), failed))
            ];
            StringWriter writer = new() { NewLine = "\n" };

            PlanCommand.Print(plans, writer);

            Assert.That(writer.ToString().Split('\n'), Is.EqualTo(new[] {
                "Severance.S02E03.1080p.WEB-DL → Сериалы (Правило «Сериал по номеру сезона»)",
                "  VIDEO/Downloads/Severance.S02E03.1080p.WEB-DL/Severance.S02E03.mkv → VIDEO/Series/Severance/Season 02/Severance.S02E03.mkv",
                "  пропущен Severance.S02E03.1080p.WEB-DL/RARBG.txt (Extra)",
                "Unknown.Mix → без категории (Ни одно правило не подошло)",
                "Dune.Part.Two.2024.2160p → Фильмы (Правило «Фильм»)",
                "  ошибка: Для категории не указана папка назначения.",
                ""
            }));
        }

        [Test]
        public void Print_PlanWithWarning_WritesWarningLineAfterFileLines_Test() {
            PlacementPlan plan = new(
                SeriesId,
                "Music",
                [
                    new PlannedFile(
                        "Downloads/Исполнитель – 1984 – Альбом/01.flac",
                        "Music/Исполнитель – 1984 – Альбом/01.flac",
                        FileAction.Hardlink,
                        31457280)
                ],
                [new SkippedFile("Исполнитель – 1984 – Альбом/cover.jpg", SkipReason.Extra, null)],
                false,
                null,
                "Имя не подошло под разбор категории «Музыка»: 1 файл разложено как в раздаче.");
            List<TorrentPlanDto> plans = [
                new TorrentPlanDto(
                    "Исполнитель – 1984 – Альбом",
                    "Музыка",
                    new PreviewResultDto(new ClassificationResult(SeriesId, "Музыка", "Правило «Музыка»"), plan))
            ];
            StringWriter writer = new() { NewLine = "\n" };

            PlanCommand.Print(plans, writer);

            Assert.That(writer.ToString().Split('\n'), Is.EqualTo(new[] {
                "Исполнитель – 1984 – Альбом → Музыка (Правило «Музыка»)",
                "  Downloads/Исполнитель – 1984 – Альбом/01.flac → Music/Исполнитель – 1984 – Альбом/01.flac",
                "  пропущен Исполнитель – 1984 – Альбом/cover.jpg (Extra)",
                "  предупреждение: Имя не подошло под разбор категории «Музыка»: 1 файл разложено как в раздаче.",
                ""
            }));
        }

        [Test]
        public async Task RunAsync_TransmissionNotConfigured_ReturnsTwoAndWritesMessageToStderr_Test() {
            Dictionary<string, string> variables = new() {
                ["STOWAGE_ADMIN_PASSWORD"] = "correct horse",
                ["STOWAGE_STATE_DIR"] = Path.Combine(Path.GetTempPath(), "stowage-tests", Guid.NewGuid().ToString("N"))
            };
            foreach((string name, string value) in variables) {
                Environment.SetEnvironmentVariable(name, value);
            }

            TextWriter originalError = Console.Error;
            StringWriter error = new();
            Console.SetError(error);
            try {
                int exitCode = await PlanCommand.RunAsync(["plan"]);

                Assert.That(exitCode, Is.EqualTo(2));
                Assert.That(
                    error.ToString(),
                    Is.EqualTo("Адрес Transmission не указан. Укажите его в «Настройки → Transmission»." + Environment.NewLine));
            } finally {
                Console.SetError(originalError);
                foreach(string name in variables.Keys) {
                    Environment.SetEnvironmentVariable(name, null);
                }

                Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
                Directory.Delete(variables["STOWAGE_STATE_DIR"], true);
            }
        }
    }
}
