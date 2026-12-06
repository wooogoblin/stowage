using Microsoft.EntityFrameworkCore;
using Stowage.Core.Placements;
using Stowage.Core.Planning;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Service.Storage;
using Stowage.Service.Tests.Support;

namespace Stowage.Service.Tests.Storage {
    [TestFixture]
    public class PlacementRepositoryTests {
        const string HashOne = "9f3c1d2e4b5a69788796a5b4c3d2e1f001122334";
        const string HashTwo = "0a1b2c3d4e5f60718293a4b5c6d7e8f901234567";
        const string HashThree = "aabbccddeeff00112233445566778899aabbccdd";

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
        public async Task AddAsync_PlacementWithFilesAndFingerprints_ReadsBackSameData_Test() {
            Placement placement = PlacementFactory.Create("Severance.S02E03.1080p.WEB-DL", HashOne);
            placement.Files[0].State = PlacementFileState.Installed;
            placement.Files[0].SourceFingerprint = new FileFingerprint(1_500_000_000, PlacementFactory.FileTime);
            placement.Files[0].ResultFingerprint = new FileFingerprint(1_500_000_000, PlacementFactory.FileTime);
            placement.PlannedCleanup = new CleanupPolicy(CleanupKind.AfterThreshold, 14, 1.5);
            placement.PlannedCollisionPolicy = CollisionPolicy.Skip;
            placement.TorrentPresent = false;
            placement.SkippedFiles = [
                new SkippedFile("Severance.S02E03.1080p.WEB-DL/RARBG.txt", SkipReason.Extra, null),
                new SkippedFile(
                    "Severance.S02E03.1080p.WEB-DL/Extras/Making.of.mkv",
                    SkipReason.TemplateFailed,
                    new LocalizedText(TextCodes.TokenNoValue, ("token", "{season}"), ("name", "Extras/Making.of.mkv")))
            ];
            await using(StowageDbContext context = database.CreateContext()) {
                await new PlacementRepository(context).AddAsync(placement, CancellationToken.None);
            }

            await using StowageDbContext reading = database.CreateContext();
            Placement loaded = (await new PlacementRepository(reading).FindAsync(placement.Id, CancellationToken.None))!;

            Assert.That(loaded.TorrentHash, Is.EqualTo(HashOne));
            Assert.That(loaded.TorrentAddedAt, Is.EqualTo(PlacementFactory.BaseTime));
            Assert.That(loaded.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(loaded.CategoryId, Is.EqualTo(placement.CategoryId));
            Assert.That(loaded.Reason, Is.EqualTo(new LocalizedText(TextCodes.RuleMatched, ("rule", "TV episode by season number"))));
            Assert.That(loaded.Error, Is.Null);
            Assert.That(loaded.DestinationRoot, Is.EqualTo("VIDEO/Series"));
            Assert.That(loaded.CoversAllFiles, Is.True);
            Assert.That(loaded.PlannedCleanup, Is.EqualTo(placement.PlannedCleanup));
            Assert.That(loaded.PlannedCollisionPolicy, Is.EqualTo(CollisionPolicy.Skip));
            Assert.That(loaded.TorrentPresent, Is.False);
            Assert.That(loaded.SkippedFiles, Is.EqualTo(placement.SkippedFiles));
            Assert.That(loaded.Files.Select(f => f.Id), Is.EqualTo(placement.Files.Select(f => f.Id)));
            Assert.That(loaded.Files[0].State, Is.EqualTo(PlacementFileState.Installed));
            Assert.That(loaded.Files[0].SourceFingerprint, Is.EqualTo(new FileFingerprint(1_500_000_000, PlacementFactory.FileTime)));
            Assert.That(loaded.Files[0].ResultFingerprint, Is.EqualTo(new FileFingerprint(1_500_000_000, PlacementFactory.FileTime)));
            Assert.That(loaded.Files[0].SourceFingerprint!.LastWriteUtc.Kind, Is.EqualTo(DateTimeKind.Utc));
            Assert.That(loaded.Files[1].SourceFingerprint, Is.Null);
            Assert.That(loaded.Files[1].ResultFingerprint, Is.Null);
        }

        [Test]
        public async Task AddAsync_Placement_StoresEnumsAsText_Test() {
            await using StowageDbContext context = database.CreateContext();
            await new PlacementRepository(context).AddAsync(
                PlacementFactory.Create("Severance.S02E03.1080p.WEB-DL", HashOne),
                CancellationToken.None);

            List<string> statuses = await context.Database
                .SqlQueryRaw<string>("SELECT Status AS Value FROM Placements")
                .ToListAsync();
            List<string> states = await context.Database
                .SqlQueryRaw<string>("SELECT State AS Value FROM PlacementFiles")
                .ToListAsync();

            Assert.That(statuses, Is.EqualTo(new[] { "Planned" }));
            Assert.That(states, Is.EqualTo(new[] { "Pending", "Pending" }));
        }

        [Test]
        public async Task GetAllAsync_FilesAddedOutOfOrder_ReturnsFilesByOrder_Test() {
            Placement placement = PlacementFactory.Create("Severance.S02", HashOne, 3);
            placement.Files.Reverse();
            await using(StowageDbContext context = database.CreateContext()) {
                await new PlacementRepository(context).AddAsync(placement, CancellationToken.None);
            }

            await using StowageDbContext reading = database.CreateContext();
            IReadOnlyList<Placement> all = await new PlacementRepository(reading).GetAllAsync(CancellationToken.None);

            Assert.That(all.Single().Files.Select(f => f.Order), Is.EqualTo(new[] { 0, 1, 2 }));
        }

        [Test]
        public async Task FindByTorrentAsync_HashAndAddedAt_FindsOnlyExactTorrent_Test() {
            Placement placement = PlacementFactory.Create("Severance.S02E03.1080p.WEB-DL", HashOne);
            await using(StowageDbContext context = database.CreateContext()) {
                await new PlacementRepository(context).AddAsync(placement, CancellationToken.None);
            }

            await using StowageDbContext reading = database.CreateContext();
            PlacementRepository repository = new(reading);

            Assert.That(
                (await repository.FindByTorrentAsync(HashOne, PlacementFactory.BaseTime, CancellationToken.None))!.Id,
                Is.EqualTo(placement.Id));
            Assert.That(
                await repository.FindByTorrentAsync(HashOne, PlacementFactory.BaseTime.AddSeconds(1), CancellationToken.None),
                Is.Null);
            Assert.That(await repository.FindByTorrentAsync(HashTwo, PlacementFactory.BaseTime, CancellationToken.None), Is.Null);
        }

        [Test]
        public async Task AddAsync_SameTorrentTwice_ThrowsDbUpdateException_Test() {
            await using StowageDbContext context = database.CreateContext();
            PlacementRepository repository = new(context);
            await repository.AddAsync(PlacementFactory.Create("Severance.S02E03", HashOne), CancellationToken.None);

            Assert.ThrowsAsync<DbUpdateException>(
                () => repository.AddAsync(PlacementFactory.Create("Severance.S02E03", HashOne), CancellationToken.None));
        }

        [Test]
        public async Task SaveFileAsync_ChangedFileState_UpdatesExactlyOneRow_Test() {
            Placement placement = PlacementFactory.Create("Severance.S02", HashOne, 3);
            await using(StowageDbContext context = database.CreateContext()) {
                await new PlacementRepository(context).AddAsync(placement, CancellationToken.None);
            }

            SqlCommandRecorder recorder = new();
            await using StowageDbContext working = database.CreateContext(recorder);
            PlacementRepository repository = new(working);
            Placement loaded = (await repository.FindAsync(placement.Id, CancellationToken.None))!;
            recorder.Commands.Clear();
            PlacementFile file = loaded.Files[1];
            file.State = PlacementFileState.Staged;
            file.SourceFingerprint = new FileFingerprint(1_500_000_001, PlacementFactory.FileTime);

            await repository.SaveFileAsync(file, CancellationToken.None);

            List<string> updates = recorder.Commands.Where(c => c.StartsWith("UPDATE", StringComparison.Ordinal)).ToList();
            Assert.That(updates.Count, Is.EqualTo(1));
            Assert.That(updates[0], Does.StartWith("UPDATE \"PlacementFiles\""));
            await using StowageDbContext reading = database.CreateContext();
            Placement stored = (await new PlacementRepository(reading).FindAsync(placement.Id, CancellationToken.None))!;
            Assert.That(stored.Files.Select(f => f.State), Is.EqualTo(new[] {
                PlacementFileState.Pending,
                PlacementFileState.Staged,
                PlacementFileState.Pending
            }));
        }

        [Test]
        public async Task SaveAsync_ReplacedFiles_DeletesOldRowsAndInsertsNewOnes_Test() {
            Placement placement = PlacementFactory.Create("Severance.S02", HashOne, 2);
            await using(StowageDbContext context = database.CreateContext()) {
                await new PlacementRepository(context).AddAsync(placement, CancellationToken.None);
            }

            await using StowageDbContext working = database.CreateContext();
            PlacementRepository repository = new(working);
            Placement loaded = (await repository.FindAsync(placement.Id, CancellationToken.None))!;
            List<Guid> replacementIds = [Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()];
            loaded.Files = replacementIds
                .Select((id, index) => new PlacementFile {
                    Id = id,
                    PlacementId = loaded.Id,
                    Order = index,
                    Source = $"VIDEO/Downloads/Severance.S02/E0{index + 1}.mkv",
                    Destination = $"VIDEO/Series/Severance/Season 02/E0{index + 1}.mkv",
                    Action = FileAction.Copy,
                    Length = 100 + index,
                    State = PlacementFileState.Pending
                })
                .ToList();

            await repository.SaveAsync(loaded, CancellationToken.None);

            await using StowageDbContext reading = database.CreateContext();
            List<Guid> storedIds = await reading.PlacementFiles.OrderBy(f => f.Order).Select(f => f.Id).ToListAsync();
            Assert.That(storedIds, Is.EqualTo(replacementIds));
        }

        [Test]
        public async Task SaveAsync_AfterFailedSave_ClearsTrackerSoNextSavePasses_Test() {
            Placement first = PlacementFactory.Create("Severance.S02E03", HashOne);
            Placement second = PlacementFactory.Create("Severance.S02E04", HashTwo);
            await using(StowageDbContext context = database.CreateContext()) {
                PlacementRepository seed = new(context);
                await seed.AddAsync(first, CancellationToken.None);
                await seed.AddAsync(second, CancellationToken.None);
            }

            await using StowageDbContext working = database.CreateContext();
            PlacementRepository repository = new(working);
            Placement loaded = (await repository.FindAsync(second.Id, CancellationToken.None))!;
            loaded.TorrentHash = HashOne;
            Assert.ThrowsAsync<DbUpdateException>(() => repository.SaveAsync(loaded, CancellationToken.None));

            Placement fresh = (await repository.FindAsync(second.Id, CancellationToken.None))!;
            Assert.That(fresh.TorrentHash, Is.EqualTo(HashTwo));
            fresh.Status = PlacementStatus.Failed;
            fresh.Error = new LocalizedText(TextCodes.InternalError, ("type", "IOException"), ("error", "Input/output error"));
            await repository.SaveAsync(fresh, CancellationToken.None);

            await using StowageDbContext reading = database.CreateContext();
            Placement stored = (await new PlacementRepository(reading).FindAsync(second.Id, CancellationToken.None))!;
            Assert.That(stored.Status, Is.EqualTo(PlacementStatus.Failed));
            Assert.That(stored.Error, Is.EqualTo(new LocalizedText(TextCodes.InternalError, ("type", "IOException"), ("error", "Input/output error"))));
        }

        [Test]
        public async Task FindAsync_TextsFromVersion010_ReadsThemAsPlainText_Test() {
            Placement placement = PlacementFactory.Create("Severance.S02E03.1080p.WEB-DL", HashOne);
            await using(StowageDbContext context = database.CreateContext()) {
                await new PlacementRepository(context).AddAsync(placement, CancellationToken.None);
                await context.Database.ExecuteSqlRawAsync(
                    "UPDATE Placements SET Reason = {0}, Error = {1}, SkippedFiles = {2} WHERE Id = {3}",
                    "Rule \"TV episode by season number\"",
                    "Path is already taken: VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL.mkv",
                    "[{\"path\":\"Severance.S02E03.1080p.WEB-DL/Extras/Making.of.mkv\",\"reason\":\"TemplateFailed\",\"detail\":\"No value for token {season} in \\\"Extras/Making.of.mkv\\\"\"}]",
                    placement.Id);
            }

            await using StowageDbContext reading = database.CreateContext();
            Placement loaded = (await new PlacementRepository(reading).FindAsync(placement.Id, CancellationToken.None))!;

            Assert.That(loaded.Reason, Is.EqualTo(new LocalizedText(TextCodes.Text, ("text", "Rule \"TV episode by season number\""))));
            Assert.That(
                loaded.Error,
                Is.EqualTo(new LocalizedText(
                    TextCodes.Text,
                    ("text", "Path is already taken: VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL.mkv"))));
            Assert.That(
                loaded.SkippedFiles,
                Is.EqualTo(new[] {
                    new SkippedFile(
                        "Severance.S02E03.1080p.WEB-DL/Extras/Making.of.mkv",
                        SkipReason.TemplateFailed,
                        new LocalizedText(TextCodes.Text, ("text", "No value for token {season} in \"Extras/Making.of.mkv\"")))
                }));
        }

        [Test]
        public async Task DeleteAsync_PlacementWithFiles_RemovesFilesToo_Test() {
            Placement placement = PlacementFactory.Create("Severance.S02", HashOne, 3);
            await using StowageDbContext context = database.CreateContext();
            PlacementRepository repository = new(context);
            await repository.AddAsync(placement, CancellationToken.None);

            await repository.DeleteAsync(placement, CancellationToken.None);

            await using StowageDbContext reading = database.CreateContext();
            Assert.That(await reading.Placements.CountAsync(), Is.EqualTo(0));
            Assert.That(await reading.PlacementFiles.CountAsync(), Is.EqualTo(0));
        }

        [Test]
        public async Task DeleteFinishedBeforeAsync_OldFinishedWithoutActiveTorrent_DeletesOnlyThoseWithFiles_Test() {
            DateTimeOffset limit = PlacementFactory.BaseTime.AddDays(10);
            Placement doneOld = Old(PlacementFactory.Create("Done.Old", "h01", 2, PlacementStatus.Done));
            Placement doneActive = Old(PlacementFactory.Create("Done.Active", HashOne, 1, PlacementStatus.Done));
            Placement doneRecent = PlacementFactory.Create("Done.Recent", "h03", 1, PlacementStatus.Done);
            doneRecent.UpdatedAt = limit.AddDays(1);
            Placement failedOld = Old(PlacementFactory.Create("Failed.Old", "h04", 1, PlacementStatus.Failed));
            Placement ignoredOld = Old(PlacementFactory.Create("Ignored.Old", "h05", 1, PlacementStatus.Ignored));
            Placement rolledBackOld = Old(PlacementFactory.Create("RolledBack.Old", "h06", 1, PlacementStatus.RolledBack));
            Placement plannedOld = Old(PlacementFactory.Create("Planned.Old", "h07", 1, PlacementStatus.Planned));
            await using StowageDbContext context = database.CreateContext();
            PlacementRepository repository = new(context);
            foreach(Placement placement in new[] { doneOld, doneActive, doneRecent, failedOld, ignoredOld, rolledBackOld, plannedOld }) {
                await repository.AddAsync(placement, CancellationToken.None);
            }

            int deleted = await repository.DeleteFinishedBeforeAsync(limit, [HashOne], CancellationToken.None);

            await using StowageDbContext reading = database.CreateContext();
            Assert.That(deleted, Is.EqualTo(3));
            Assert.That(
                await reading.Placements.OrderBy(p => p.TorrentName).Select(p => p.TorrentName).ToListAsync(),
                Is.EqualTo(new[] { "Done.Active", "Done.Recent", "Failed.Old", "Planned.Old" }));
            Assert.That(await reading.PlacementFiles.CountAsync(), Is.EqualTo(4));
        }

        static Placement Old(Placement placement) {
            placement.UpdatedAt = PlacementFactory.BaseTime;
            return placement;
        }
    }
}
