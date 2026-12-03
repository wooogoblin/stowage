using Stowage.Core.Journal;
using Stowage.Service.Storage;
using Stowage.Service.Tests.Support;

namespace Stowage.Service.Tests.Storage {
    [TestFixture]
    public class JournalRepositoryTests {
        static readonly Guid FirstPlacement = Guid.Parse("11111111-1111-1111-1111-111111111111");
        static readonly Guid SecondPlacement = Guid.Parse("22222222-2222-2222-2222-222222222222");

        TestDatabase database = null!;
        StowageDbContext context = null!;
        JournalRepository repository = null!;
        List<JournalEntry> entries = null!;

        [SetUp]
        public async Task SetUp() {
            database = new TestDatabase();
            context = database.CreateContext();
            repository = new JournalRepository(context);
            DateTimeOffset start = PlacementFactory.BaseTime;
            entries = [
                Entry(start, JournalLevel.Info, FirstPlacement, "Severance.S02E03", "Найдена раздача"),
                Entry(start.AddMinutes(1), JournalLevel.Info, FirstPlacement, "Severance.S02E03", "Начата раскладка"),
                Entry(start.AddMinutes(2), JournalLevel.Error, FirstPlacement, "Severance.S02E03", "Раскладка остановлена: Путь уже занят"),
                Entry(start.AddMinutes(3), JournalLevel.Warning, SecondPlacement, "Dune.Part.Two.2024", "Удаление отложено: файл используется")
            ];
            foreach(JournalEntry entry in entries) {
                await repository.AddAsync(entry, CancellationToken.None);
            }
        }

        [TearDown]
        public void TearDown() {
            context.Dispose();
            database.Dispose();
        }

        [Test]
        public async Task GetAsync_NoFilter_ReturnsNewestFirst_Test() {
            IReadOnlyList<JournalEntry> result = await repository.GetAsync(
                new JournalFilter(null, null, null, 10),
                CancellationToken.None);

            Assert.That(result, Is.EqualTo(Enumerable.Reverse(entries).ToList()));
        }

        [Test]
        public async Task GetAsync_PlacementFilter_ReturnsOnlyThatPlacement_Test() {
            IReadOnlyList<JournalEntry> result = await repository.GetAsync(
                new JournalFilter(SecondPlacement, null, null, 10),
                CancellationToken.None);

            Assert.That(result, Is.EqualTo(new[] { entries[3] }));
        }

        [Test]
        public async Task GetAsync_MinLevelWarning_ReturnsWarningsAndErrors_Test() {
            IReadOnlyList<JournalEntry> result = await repository.GetAsync(
                new JournalFilter(null, JournalLevel.Warning, null, 10),
                CancellationToken.None);

            Assert.That(result, Is.EqualTo(new[] { entries[3], entries[2] }));
        }

        [Test]
        public async Task GetAsync_SearchInCyrillic_IgnoresCase_Test() {
            IReadOnlyList<JournalEntry> result = await repository.GetAsync(
                new JournalFilter(null, null, "РАСКЛАДК", 10),
                CancellationToken.None);

            Assert.That(result, Is.EqualTo(new[] { entries[2], entries[1] }));
        }

        [Test]
        public async Task GetAsync_SearchByTorrentName_MatchesName_Test() {
            IReadOnlyList<JournalEntry> result = await repository.GetAsync(
                new JournalFilter(null, null, "dune", 10),
                CancellationToken.None);

            Assert.That(result, Is.EqualTo(new[] { entries[3] }));
        }

        [Test]
        public async Task GetAsync_LimitWithSearch_StopsAtLimit_Test() {
            IReadOnlyList<JournalEntry> result = await repository.GetAsync(
                new JournalFilter(null, null, "severance", 2),
                CancellationToken.None);

            Assert.That(result, Is.EqualTo(new[] { entries[2], entries[1] }));
        }

        [Test]
        public async Task GetAsync_LimitWithoutSearch_ReturnsNewestEntries_Test() {
            IReadOnlyList<JournalEntry> result = await repository.GetAsync(
                new JournalFilter(null, null, null, 1),
                CancellationToken.None);

            Assert.That(result, Is.EqualTo(new[] { entries[3] }));
        }

        [Test]
        public async Task DeleteBeforeAsync_Limit_RemovesOlderEntriesOnly_Test() {
            int deleted = await repository.DeleteBeforeAsync(PlacementFactory.BaseTime.AddMinutes(2), CancellationToken.None);

            IReadOnlyList<JournalEntry> rest = await repository.GetAsync(
                new JournalFilter(null, null, null, 10),
                CancellationToken.None);
            Assert.That(deleted, Is.EqualTo(2));
            Assert.That(rest, Is.EqualTo(new[] { entries[3], entries[2] }));
        }

        static JournalEntry Entry(DateTimeOffset time, JournalLevel level, Guid placementId, string torrent, string message) {
            return new JournalEntry(Guid.NewGuid(), time, level, placementId, torrent, message);
        }
    }
}
