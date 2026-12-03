using System.Text.Json;
using Stowage.Core;
using Stowage.Core.Settings;
using Stowage.Service.Storage;
using Stowage.Service.Tests.Support;

namespace Stowage.Service.Tests.Storage {
    [TestFixture]
    public class SettingsRepositoryTests {
        TestDatabase database = null!;

        [SetUp]
        public void SetUp() {
            database = new TestDatabase();
        }

        [TearDown]
        public void TearDown() {
            database.Dispose();
        }

        [Test]
        public async Task GetAsync_NothingSaved_ReturnsDefaultSettingsWithRevisionZero_Test() {
            await using StowageDbContext context = database.CreateContext();

            StowageSettings settings = await new SettingsRepository(context).GetAsync(CancellationToken.None);

            Assert.That(Serialize(settings), Is.EqualTo(Serialize(DefaultSettingsBuilder.Build())));
            Assert.That(settings.Revision, Is.EqualTo(0));
        }

        [Test]
        public async Task SaveAsync_FirstSave_StoresRevisionOneAndReadsBackSameSettings_Test() {
            StowageSettings changed = DefaultSettingsBuilder.Build() with {
                Mode = ProcessingMode.Approval,
                PollIntervalSeconds = 120,
                RetentionDays = 30
            };
            await using StowageDbContext context = database.CreateContext();

            StowageSettings saved = await new SettingsRepository(context).SaveAsync(changed, CancellationToken.None);

            await using StowageDbContext reading = database.CreateContext();
            StowageSettings loaded = await new SettingsRepository(reading).GetAsync(CancellationToken.None);
            Assert.That(saved.Revision, Is.EqualTo(1));
            Assert.That(Serialize(loaded), Is.EqualTo(Serialize(changed with { Revision = 1 })));
        }

        [Test]
        public async Task SaveAsync_ConsecutiveSaves_AdvanceRevisionEachTime_Test() {
            await using StowageDbContext context = database.CreateContext();
            SettingsRepository repository = new(context);

            StowageSettings first = await repository.SaveAsync(DefaultSettingsBuilder.Build(), CancellationToken.None);
            StowageSettings second = await repository.SaveAsync(first with { PollIntervalSeconds = 30 }, CancellationToken.None);

            Assert.That(first.Revision, Is.EqualTo(1));
            Assert.That(second.Revision, Is.EqualTo(2));
            Assert.That((await repository.GetAsync(CancellationToken.None)).PollIntervalSeconds, Is.EqualTo(30));
        }

        [Test]
        public async Task SaveAsync_StaleRevision_ThrowsConflictAndKeepsStoredSettings_Test() {
            await using StowageDbContext context = database.CreateContext();
            SettingsRepository repository = new(context);
            StowageSettings initial = await repository.GetAsync(CancellationToken.None);
            await repository.SaveAsync(initial with { PollIntervalSeconds = 30 }, CancellationToken.None);

            SettingsConflictException? exception = Assert.ThrowsAsync<SettingsConflictException>(
                () => repository.SaveAsync(initial with { PollIntervalSeconds = 600 }, CancellationToken.None));

            StowageSettings stored = await repository.GetAsync(CancellationToken.None);
            Assert.That(exception!.Message, Is.EqualTo("Настройки изменились в другой вкладке."));
            Assert.That(stored.PollIntervalSeconds, Is.EqualTo(30));
            Assert.That(stored.Revision, Is.EqualTo(1));
        }

        [Test]
        public async Task SaveAsync_NothingStoredButRevisionPositive_ThrowsConflict_Test() {
            await using StowageDbContext context = database.CreateContext();

            Assert.ThrowsAsync<SettingsConflictException>(
                () => new SettingsRepository(context).SaveAsync(DefaultSettingsBuilder.Build() with { Revision = 3 }, CancellationToken.None));
        }

        static string Serialize(StowageSettings settings) {
            return JsonSerializer.Serialize(settings, StowageJson.Options);
        }
    }
}
