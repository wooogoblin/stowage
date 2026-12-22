using Moq;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Settings;
using Stowage.Core.Tests.Fakes;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Core.Tests.Processing {
    [TestFixture]
    public class PlacementProcessorTests {
        const string EpisodeName = "Severance.S02E03.1080p.WEB-DL.mkv";
        const string Source = "VIDEO/Downloads/Severance.S02E03.1080p.WEB-DL.mkv";
        const string Destination = "VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL.mkv";
        static readonly LocalizedText RuleReason = new(TextCodes.RuleMatched, ("rule", "TV episode by season number"));
        static readonly LocalizedText TransmissionDown = new(TextCodes.TransmissionUnavailable, ("error", "Connection refused"));
        const long Length = 2 * TorrentBuilder.GiB;

        static readonly CleanupPolicy Immediately = new(CleanupKind.Immediately, null, null);

        static TorrentDto Episode() {
            return TorrentBuilder.Create(EpisodeName).WithFile(EpisodeName, Length).Build();
        }

        static StowageSettings WithSeries(StowageSettings settings, Func<Category, Category> change) {
            return TestSettings.WithCategory(settings, "TV Shows", change);
        }

        static StowageSettings WithCleanup(StowageSettings settings, CleanupPolicy cleanup) {
            return WithSeries(settings, c => c with { Cleanup = cleanup });
        }

        static void VerifyNoRemoval(ProcessingHarness harness) {
            harness.Transmission.Verify(
                t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Test]
        public async Task ProcessAsync_IncompleteTorrent_CreatesNothing_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = TorrentBuilder.Create(EpisodeName)
                .WithStatus(TorrentStatus.Downloading)
                .WithPercentDone(0.4)
                .WithFile(EpisodeName, Length, bytesCompleted: Length / 2)
                .Build();
            harness.AddTorrent(torrent);

            await harness.ProcessAsync(torrent, null);

            Assert.That(harness.Placements.Items, Is.Empty);
            Assert.That(harness.Journal.Entries, Is.Empty);
        }

        [Test]
        public async Task ProcessAsync_NewTorrentInDryRun_CreatesPlannedPlacementAndWritesNothing_Test() {
            ProcessingHarness harness = new(ProcessingMode.DryRun);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);

            await harness.ProcessAsync(torrent, null);

            Placement placement = harness.Placements.Items.Single();
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(placement.CategoryId, Is.EqualTo(TestSettings.Category(harness.Settings, "TV Shows").Id));
            Assert.That(placement.Reason, Is.EqualTo(RuleReason));
            Assert.That(placement.Error, Is.Null);
            Assert.That(placement.TorrentHash, Is.EqualTo(torrent.Hash));
            Assert.That(placement.TorrentAddedAt, Is.EqualTo(torrent.AddedAt));
            Assert.That(placement.TorrentId, Is.EqualTo(torrent.Id));
            Assert.That(placement.TorrentName, Is.EqualTo(EpisodeName));
            Assert.That(placement.Action, Is.EqualTo(FileAction.Hardlink));
            Assert.That(placement.DestinationRoot, Is.EqualTo("VIDEO/Series"));
            Assert.That(placement.CoversAllFiles, Is.True);
            Assert.That(placement.CreatedAt, Is.EqualTo(harness.Time.GetUtcNow()));
            Assert.That(placement.UpdatedAt, Is.EqualTo(harness.Time.GetUtcNow()));
            Assert.That(
                placement.Files.Select(f => (f.PlacementId, f.Order, f.Source, f.Destination, f.Action, f.Length, f.State)),
                Is.EqualTo(new[] { (placement.Id, 0, Source, Destination, FileAction.Hardlink, Length, PlacementFileState.Pending) }));
            Assert.That(harness.Journal.Messages, Is.EqualTo(new[] { "Torrent found" }));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
            Assert.That(harness.FileSystem.Calls, Is.Empty);
        }

        [TestCase(ProcessingMode.DryRun)]
        [TestCase(ProcessingMode.Approval)]
        public async Task ProcessAsync_PlannedWithoutAutomaticMode_IsNotApplied_Test(ProcessingMode mode) {
            ProcessingHarness harness = new(mode);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);

            Placement placement = await harness.ProcessNewAsync(torrent);
            await harness.ProcessAsync(torrent, placement);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
            Assert.That(harness.Journal.Messages, Is.EqualTo(new[] { "Torrent found" }));
        }

        [Test]
        public async Task ProcessAsync_AutomaticMode_AppliesPlanAndLogsSteps_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);

            Placement placement = await harness.ProcessNewAsync(torrent);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Error, Is.Null);
            Assert.That(placement.Files.Single().State, Is.EqualTo(PlacementFileState.Installed));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source, Destination }));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] { "Torrent found", "Placing started", "Files placed: 1, skipped: 0" }));
            VerifyNoRemoval(harness);
        }

        [Test]
        public async Task ProcessAsync_NoRuleMatches_CreatesUnclassifiedPlacement_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = TorrentBuilder.Create("Documentary.Collection")
                .WithFile("Documentary.Collection/Part1.mkv", 3 * TorrentBuilder.GiB)
                .WithFile("Documentary.Collection/Part2.mkv", 3 * TorrentBuilder.GiB)
                .Build();
            harness.AddTorrent(torrent);

            Placement placement = await harness.ProcessNewAsync(torrent);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Unclassified));
            Assert.That(placement.CategoryId, Is.Null);
            Assert.That(placement.Reason, Is.EqualTo(new LocalizedText(TextCodes.NoRuleMatched)));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.NoRuleMatched)));
            Assert.That(placement.Files, Is.Empty);
            Assert.That(harness.Journal.Messages, Is.EqualTo(new[] { "Torrent found" }));
        }

        [Test]
        public async Task ProcessAsync_CategoryWithoutDestination_CreatesUnclassifiedWithPlanError_Test() {
            StowageSettings settings = WithSeries(TestSettings.Create(ProcessingMode.Automatic), c => c with { Destination = "" });
            ProcessingHarness harness = new(settings);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);

            Placement placement = await harness.ProcessNewAsync(torrent);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Unclassified));
            Assert.That(placement.CategoryId, Is.EqualTo(TestSettings.Category(harness.Settings, "TV Shows").Id));
            Assert.That(placement.Reason, Is.EqualTo(RuleReason));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.CategoryDestinationMissing, ("category", "TV Shows"))));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
        }

        [Test]
        public async Task ProcessAsync_PlanChangedBetweenScans_ReplacesFilesAndLogsUpdate_Test() {
            ProcessingHarness harness = new(ProcessingMode.Approval);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            StowageSettings changed = WithSeries(harness.Settings, c => c with { Destination = "VIDEO/TV" });

            await harness.ProcessAsync(torrent, placement, changed);

            Assert.That(placement.DestinationRoot, Is.EqualTo("VIDEO/TV"));
            Assert.That(
                placement.Files.Select(f => f.Destination),
                Is.EqualTo(new[] { "VIDEO/TV/Severance/Season 02/Severance.S02E03.1080p.WEB-DL.mkv" }));
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(harness.Journal.Messages, Is.EqualTo(new[] { "Torrent found", "Plan updated" }));
            Assert.That(harness.Placements.SaveCount, Is.EqualTo(1));
        }

        [Test]
        public async Task ProcessAsync_PlanUnchanged_SavesAndLogsNothing_Test() {
            ProcessingHarness harness = new(ProcessingMode.Approval);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            Guid fileId = placement.Files.Single().Id;

            await harness.ProcessAsync(torrent, placement);

            Assert.That(placement.Files.Single().Id, Is.EqualTo(fileId));
            Assert.That(harness.Placements.SaveCount, Is.EqualTo(0));
            Assert.That(harness.Journal.Messages, Is.EqualTo(new[] { "Torrent found" }));
        }

        [Test]
        public async Task ProcessAsync_DestinationRemovedFromCategory_MovesPlannedToUnclassified_Test() {
            ProcessingHarness harness = new(ProcessingMode.Approval);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            StowageSettings changed = WithSeries(harness.Settings, c => c with { Destination = "" });

            await harness.ProcessAsync(torrent, placement, changed);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Unclassified));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.CategoryDestinationMissing, ("category", "TV Shows"))));
            Assert.That(placement.Files, Is.Empty);
            Assert.That(harness.Journal.Messages, Is.EqualTo(new[] { "Torrent found", "Plan updated" }));
        }

        [Test]
        public async Task ProcessAsync_ManualCategory_IsUsedInsteadOfClassifier_Test() {
            ProcessingHarness harness = new(ProcessingMode.Approval);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            Guid movies = TestSettings.Category(harness.Settings, "Movies").Id;
            placement.ManualCategoryId = movies;

            await harness.ProcessAsync(torrent, placement);

            Assert.That(placement.CategoryId, Is.EqualTo(movies));
            Assert.That(placement.Reason, Is.EqualTo(new LocalizedText(TextCodes.CategoryChosenManually)));
            Assert.That(placement.DestinationRoot, Is.EqualTo("VIDEO/Movies"));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] {
                    "Torrent found",
                    "The path template of category \"Movies\" did not fully match: 1 file(s) kept the original folders.",
                    "Plan updated"
                }));
        }

        [Test]
        public async Task ProcessAsync_InterruptedApplyInAutomaticMode_ResumesWithoutRelinking_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            harness.FileSystem.FailOn("MoveNoReplace", Destination, new InvalidOperationException("process crashed"));
            Assert.ThrowsAsync<InvalidOperationException>(() => harness.ProcessAsync(torrent, null));
            Placement placement = harness.Placements.Items.Single();
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Applying));
            Assert.That(placement.Files.Single().State, Is.EqualTo(PlacementFileState.Staged));

            await harness.ProcessAsync(torrent, placement);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Files.Single().State, Is.EqualTo(PlacementFileState.Installed));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source, Destination }));
            Assert.That(harness.FileSystem.Calls.Count(c => c.StartsWith("CreateHardLink")), Is.EqualTo(1));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] {
                    "Torrent found",
                    "Placing started",
                    "Placing started",
                    "Files placed: 1, skipped: 0"
                }));
        }

        [Test]
        public async Task ProcessAsync_InterruptedApplyInDryRun_DoesNotResume_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            harness.FileSystem.FailOn("MoveNoReplace", Destination, new InvalidOperationException("process crashed"));
            Assert.ThrowsAsync<InvalidOperationException>(() => harness.ProcessAsync(torrent, null));
            Placement placement = harness.Placements.Items.Single();
            int calls = harness.FileSystem.Calls.Count;

            await harness.ProcessAsync(torrent, placement, TestSettings.Create(ProcessingMode.DryRun));

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Applying));
            Assert.That(harness.FileSystem.Calls.Count, Is.EqualTo(calls));
        }

        [Test]
        public async Task ProcessAsync_DestinationBusy_FailsPlacementWithErrorEntry_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            harness.FileSystem.AddFile(Destination, 1234);

            Placement placement = await harness.ProcessNewAsync(torrent);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Failed));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.DestinationBusy, ("path", Destination))));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] { "Torrent found", "Placing started", $"Placing stopped: Path is already taken: {Destination}" }));
            Assert.That(harness.Journal.Entries.Last().Level, Is.EqualTo(JournalLevel.Error));
            Assert.That(harness.Journal.Entries.Last().PlacementId, Is.EqualTo(placement.Id));
            Assert.That(harness.Journal.Entries.Last().TorrentName, Is.EqualTo(EpisodeName));
        }

        [Test]
        public async Task ApplyAsync_CategoryRemovedFromSettings_FailsPlacement_Test() {
            ProcessingHarness harness = new(ProcessingMode.Approval);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            StowageSettings withoutCategories = harness.Settings with { Categories = [] };

            await harness.PlacementProcessor.ApplyAsync(
                placement,
                torrent,
                new TorrentSnapshot(harness.Torrents, []),
                withoutCategories,
                CancellationToken.None);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Failed));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.CategoryRemoved)));
            Assert.That(
                harness.Journal.Messages.Last(),
                Is.EqualTo("Placing stopped: Category was removed from settings"));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
        }

        [TestCase(PlacementStatus.Failed)]
        [TestCase(PlacementStatus.Ignored)]
        [TestCase(PlacementStatus.RolledBack)]
        public async Task ProcessAsync_FailedIgnoredOrRolledBack_DoesNothing_Test(PlacementStatus status) {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent, TestSettings.Create(ProcessingMode.Approval));
            placement.Status = status;
            placement.Error = new LocalizedText(TextCodes.DestinationBusy, ("path", Destination));
            string journalBefore = string.Join("|", harness.Journal.Messages);

            await harness.ProcessAsync(torrent, placement);

            Assert.That(placement.Status, Is.EqualTo(status));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.DestinationBusy, ("path", Destination))));
            Assert.That(harness.Placements.SaveCount, Is.EqualTo(0));
            Assert.That(string.Join("|", harness.Journal.Messages), Is.EqualTo(journalBefore));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
        }

        [Test]
        public async Task ProcessAsync_InterruptedRollbackInAutomaticMode_CompletesRollback_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            placement.Status = PlacementStatus.RollingBack;

            await harness.ProcessAsync(torrent, placement);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.RolledBack));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
            Assert.That(harness.Journal.Messages.Last(), Is.EqualTo("Rolled back"));
        }

        [Test]
        public async Task ProcessAsync_InterruptedRollbackInDryRun_DoesNotContinue_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            placement.Status = PlacementStatus.RollingBack;

            await harness.ProcessAsync(torrent, placement, TestSettings.Create(ProcessingMode.DryRun));

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.RollingBack));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source, Destination }));
        }

        [Test]
        public async Task ProcessAsync_ImmediateCleanup_FlushesAndRequestsTorrentRemoval_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            TorrentDto torrent = TorrentBuilder.Create(EpisodeName).WithId(17).WithFile(EpisodeName, Length).Build();
            harness.AddTorrent(torrent);

            Placement placement = await harness.ProcessNewAsync(torrent);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.CleaningSource));
            Assert.That(placement.Error, Is.Null);
            Assert.That(placement.SourceRemoved, Is.False);
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] {
                    "Torrent found",
                    "Placing started",
                    "Files placed: 1, skipped: 0",
                    "Requested removal of the torrent from Transmission"
                }));
            harness.Transmission.Verify(
                t => t.RemoveWithDataAsync(
                    It.Is<TransmissionConnection>(c => c == harness.Settings.Transmission),
                    torrent.Hash,
                    It.IsAny<CancellationToken>()),
                Times.Once);
            Assert.That(
                harness.FileSystem.FlushedDirectories,
                Is.EqualTo(new[] { "VIDEO/Series/Severance/Season 02" }));
        }

        [Test]
        public async Task ProcessAsync_NeverCleanup_KeepsTorrent_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);

            Placement placement = await harness.ProcessNewAsync(torrent);
            await harness.ProcessAsync(torrent, placement);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            VerifyNoRemoval(harness);
        }

        [Test]
        public async Task ProcessAsync_CleanupDueInDryRun_DoesNotRemoveTorrent_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            StowageSettings dryRun = WithCleanup(TestSettings.Create(ProcessingMode.DryRun), Immediately);

            await harness.ProcessAsync(torrent, placement, dryRun);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            VerifyNoRemoval(harness);
        }

        [TestCase(0.5, false)]
        [TestCase(1.2, true)]
        public async Task ProcessAsync_RatioThresholdCleanup_RemovesOnlyAfterRatioReached_Test(double ratio, bool removed) {
            CleanupPolicy threshold = new(CleanupKind.AfterThreshold, null, 1.0);
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), threshold));
            TorrentDto torrent = TorrentBuilder.Create(EpisodeName).WithRatio(ratio).WithFile(EpisodeName, Length).Build();
            harness.AddTorrent(torrent);

            Placement placement = await harness.ProcessNewAsync(torrent);

            Assert.That(placement.Status, Is.EqualTo(removed ? PlacementStatus.CleaningSource : PlacementStatus.Done));
        }

        [Test]
        public async Task ProcessAsync_MoveAction_RemovesTorrentRegardlessOfCleanupPolicy_Test() {
            StowageSettings settings = WithSeries(
                TestSettings.Create(ProcessingMode.Automatic),
                c => c with { Action = FileAction.Move });
            ProcessingHarness harness = new(settings);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);

            Placement placement = await harness.ProcessNewAsync(torrent);

            Assert.That(placement.Action, Is.EqualTo(FileAction.Move));
            Assert.That(placement.Files.Single().Action, Is.EqualTo(FileAction.Hardlink));
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.CleaningSource));
            harness.Transmission.Verify(
                t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), torrent.Hash, It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Test]
        public async Task ProcessAsync_SourceFileSharedWithAnotherTorrent_DefersRemovalOnce_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            TorrentDto torrent = Episode();
            TorrentDto pack = TorrentBuilder.Create("Severance.S02.Pack")
                .WithHash("0aa1b2c3d4e5f60718293a4b5c6d7e8f90a1b2c3")
                .WithFile(EpisodeName, Length)
                .Build();
            harness.AddTorrent(torrent);
            harness.Torrents.Add(pack);

            Placement placement = await harness.ProcessNewAsync(torrent);
            await harness.ProcessAsync(torrent, placement);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(
                placement.Error,
                Is.EqualTo(new LocalizedText(TextCodes.SharedFile, ("path", Source), ("torrent", "Severance.S02.Pack"))));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] {
                    "Torrent found",
                    "Placing started",
                    "Files placed: 1, skipped: 0",
                    $"Removal postponed: file {Source} is used by torrent \"Severance.S02.Pack\""
                }));
            Assert.That(harness.Journal.Entries.Last().Level, Is.EqualTo(JournalLevel.Warning));
            VerifyNoRemoval(harness);
        }

        [Test]
        public async Task ProcessAsync_AnotherTorrentWithDifferentFiles_DoesNotBlockRemoval_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            TorrentDto torrent = Episode();
            TorrentDto other = TorrentBuilder.Create("Andor.S02E01.1080p.WEB-DL.mkv")
                .WithHash("0aa1b2c3d4e5f60718293a4b5c6d7e8f90a1b2c3")
                .WithFile("Andor.S02E01.1080p.WEB-DL.mkv", Length)
                .Build();
            harness.AddTorrent(torrent);
            harness.AddTorrent(other);

            Placement placement = await harness.ProcessNewAsync(torrent);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.CleaningSource));
        }

        [Test]
        public async Task ProcessAsync_SkippedFileInPlacement_DoesNotRemoveTorrent_Test() {
            StowageSettings settings = WithSeries(
                TestSettings.Create(ProcessingMode.Automatic),
                c => c with { CollisionPolicy = CollisionPolicy.Skip, Cleanup = Immediately });
            ProcessingHarness harness = new(settings);
            TorrentDto torrent = TorrentBuilder.Create("Severance.S02.1080p.WEB-DL")
                .WithFile("Severance.S02.1080p.WEB-DL/Severance.S02E03.1080p.WEB-DL.mkv", Length)
                .WithFile("Severance.S02.1080p.WEB-DL/Severance.S02E04.1080p.WEB-DL.mkv", Length)
                .Build();
            harness.AddTorrent(torrent);
            harness.FileSystem.AddFile(Destination, 1234);

            Placement placement = await harness.ProcessNewAsync(torrent);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.CoversAllFiles, Is.True);
            Assert.That(
                placement.Files.Select(f => f.State),
                Is.EqualTo(new[] { PlacementFileState.Skipped, PlacementFileState.Installed }));
            Assert.That(harness.Journal.Messages.Last(), Is.EqualTo("Files placed: 1, skipped: 1"));
            VerifyNoRemoval(harness);
        }

        [Test]
        public async Task ProcessAsync_SourceChangedAfterPlacement_DefersRemoval_Test() {
            StowageSettings copy = WithSeries(
                TestSettings.Create(ProcessingMode.Automatic),
                c => c with { Action = FileAction.Copy });
            ProcessingHarness harness = new(copy);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            harness.FileSystem.Modify(Source, Length + 1, new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc));

            await harness.ProcessAsync(torrent, placement, WithCleanup(copy, Immediately));

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.SourceFileChanged, ("path", Source))));
            Assert.That(harness.Journal.Messages.Last(), Is.EqualTo($"Removal postponed: source file {Source} has changed"));
            VerifyNoRemoval(harness);
        }

        [Test]
        public async Task ProcessAsync_LibraryFileDeletedAfterPlacement_DefersRemoval_Test() {
            StowageSettings copy = WithSeries(
                TestSettings.Create(ProcessingMode.Automatic),
                c => c with { Action = FileAction.Copy });
            ProcessingHarness harness = new(copy);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            harness.FileSystem.DeleteFile(Destination);

            await harness.ProcessAsync(torrent, placement, WithCleanup(copy, Immediately));

            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.LibraryFileChanged, ("path", Destination))));
            Assert.That(
                harness.Journal.Messages.Last(),
                Is.EqualTo($"Removal postponed: library file {Destination} was changed or deleted"));
            VerifyNoRemoval(harness);
        }

        [Test]
        public async Task ProcessAsync_TransmissionRefusesRemoval_KeepsCleaningSourceAndRetriesQuietly_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            harness.Transmission
                .Setup(t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(TransmissionDown, null));
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);

            Placement placement = await harness.ProcessNewAsync(torrent);
            await harness.ProcessAsync(torrent, placement);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.CleaningSource));
            Assert.That(placement.Error, Is.EqualTo(TransmissionDown));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] {
                    "Torrent found",
                    "Placing started",
                    "Files placed: 1, skipped: 0",
                    "Removal postponed: Transmission is unavailable: Connection refused"
                }));
            harness.Transmission.Verify(
                t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Exactly(2));
        }

        [Test]
        public async Task ProcessAsync_CleaningSourceAfterRecovery_RequestsRemovalAgain_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            harness.Transmission
                .SetupSequence(t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(TransmissionDown, null))
                .Returns(Task.CompletedTask);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);

            Placement placement = await harness.ProcessNewAsync(torrent);
            await harness.ProcessAsync(torrent, placement);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.CleaningSource));
            Assert.That(harness.Journal.Messages.Last(), Is.EqualTo("Requested removal of the torrent from Transmission"));
        }

        [Test]
        public async Task ProcessAsync_CleaningSourceInDryRun_DoesNotRequestRemoval_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            harness.Transmission.Invocations.Clear();

            await harness.ProcessAsync(torrent, placement, TestSettings.Create(ProcessingMode.DryRun));

            VerifyNoRemoval(harness);
        }

        [Test]
        public async Task ProcessAsync_FileSystemFailure_FailsPlacementWithoutInternalError_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            harness.FileSystem.FailOn("CreateDirectory", "VIDEO/Series/Severance/Season 02", new IOException("No space left on device"));

            Placement placement = await harness.ProcessNewAsync(torrent);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Failed));
            Assert.That(
                placement.Error,
                Is.EqualTo(new LocalizedText(TextCodes.FileSystemError, ("path", Destination), ("error", "No space left on device"))));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] {
                    "Torrent found",
                    "Placing started",
                    $"Placing stopped: File system error ({Destination}): No space left on device"
                }));
            Assert.That(harness.Journal.Entries.Last().Level, Is.EqualTo(JournalLevel.Error));
        }

        [Test]
        public async Task ProcessAsync_DestinationRootMissing_FailsPlacementAndKeepsTorrent_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            harness.FileSystem.RemoveDirectory("VIDEO/Series");
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);

            Placement placement = await harness.ProcessNewAsync(torrent);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Failed));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.DestinationDirNotFound, ("path", "VIDEO/Series"))));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
            Assert.That(harness.FileSystem.Directories, Does.Not.Contain("VIDEO/Series"));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] {
                    "Torrent found",
                    "Placing started",
                    "Placing stopped: Destination folder not found: VIDEO/Series"
                }));
            Assert.That(harness.Journal.Entries.Last().Level, Is.EqualTo(JournalLevel.Error));
            VerifyNoRemoval(harness);
        }

        [TestCase(CleanupKind.Immediately, PlacementStatus.CleaningSource)]
        [TestCase(CleanupKind.Never, PlacementStatus.Done)]
        public async Task ProcessAsync_DonePlacementOfRemovedCategory_StaysDoneAndUsesDefaultCleanup_Test(CleanupKind kind, PlacementStatus expected) {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            StowageSettings withoutCategories = harness.Settings with {
                Categories = [],
                DefaultCleanup = new CleanupPolicy(kind, null, null)
            };

            await harness.ProcessAsync(torrent, placement, withoutCategories);

            Assert.That(placement.Status, Is.EqualTo(expected));
            Assert.That(placement.Error, Is.Null);
        }

        const string MismatchedAlbum = "Pink Floyd – 1979 – The Wall";
        const string MismatchWarning = "The path template of category \"Music\" did not fully match: 1 file(s) kept the original folders.";

        static TorrentDto MismatchedAlbumTorrent() {
            return TorrentBuilder.Create(MismatchedAlbum)
                .WithFile(MismatchedAlbum + "/01.In the Flesh.flac", 31 * TorrentBuilder.MiB)
                .Build();
        }

        [Test]
        public async Task ProcessAsync_NewPlacementWithPlanWarning_WritesWarningToJournalOnce_Test() {
            ProcessingHarness harness = new(ProcessingMode.Approval);
            TorrentDto torrent = MismatchedAlbumTorrent();
            harness.AddTorrent(torrent);

            Placement placement = await harness.ProcessNewAsync(torrent);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(
                harness.Journal.Entries.Select(e => (e.Level, EnglishTexts.Format(e.Message))),
                Is.EqualTo(new[] { (JournalLevel.Info, "Torrent found"), (JournalLevel.Warning, MismatchWarning) }));
        }

        [Test]
        public async Task ProcessAsync_NextCheckWithoutPlanChange_DoesNotRepeatWarning_Test() {
            ProcessingHarness harness = new(ProcessingMode.Approval);
            TorrentDto torrent = MismatchedAlbumTorrent();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);

            await harness.ProcessAsync(torrent, placement);
            await harness.ProcessAsync(torrent, placement);

            Assert.That(harness.Journal.Messages, Is.EqualTo(new[] { "Torrent found", MismatchWarning }));
        }

        [Test]
        public async Task ProcessAsync_PlanChangesAndStillHasWarning_WritesWarningAgain_Test() {
            ProcessingHarness harness = new(ProcessingMode.Approval);
            TorrentDto torrent = MismatchedAlbumTorrent();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            StowageSettings changed = TestSettings.WithCategory(harness.Settings, "Music", c => c with { Destination = "AUDIO" });

            await harness.ProcessAsync(torrent, placement, changed);

            Assert.That(
                harness.Journal.Entries.Select(e => (e.Level, EnglishTexts.Format(e.Message))),
                Is.EqualTo(new[] {
                    (JournalLevel.Info, "Torrent found"),
                    (JournalLevel.Warning, MismatchWarning),
                    (JournalLevel.Warning, MismatchWarning),
                    (JournalLevel.Info, "Plan updated")
                }));
        }

        [Test]
        public async Task ProcessAsync_PlanChangesToOneWithoutWarning_WritesNoWarning_Test() {
            ProcessingHarness harness = new(ProcessingMode.Approval);
            TorrentDto torrent = MismatchedAlbumTorrent();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            StowageSettings changed = TestSettings.WithCategory(
                harness.Settings,
                "Music",
                c => c with { NameMismatchPolicy = NameMismatchPolicy.Skip });

            await harness.ProcessAsync(torrent, placement, changed);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Unclassified));
            Assert.That(
                placement.Error,
                Is.EqualTo(new LocalizedText(
                    TextCodes.NamePatternMismatch,
                    ("name", "Pink Floyd – 1979 – The Wall"),
                    ("category", "Music"))));
            Assert.That(harness.Journal.Messages, Is.EqualTo(new[] { "Torrent found", MismatchWarning, "Plan updated" }));
        }

        [Test]
        public async Task ProcessAsync_LibraryFileDeletedAfterFailedRemoval_DefersInsteadOfRetrying_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            harness.Transmission
                .Setup(t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(TransmissionDown, null));
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.CleaningSource));
            harness.FileSystem.DeleteFile(Destination);

            await harness.ProcessAsync(torrent, placement);

            LocalizedText changed = new(TextCodes.LibraryFileChanged, ("path", Destination));
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Error, Is.EqualTo(changed));
            Assert.That(
                harness.Journal.Messages.Last(),
                Is.EqualTo($"Removal postponed: library file {Destination} was changed or deleted"));
            harness.Transmission.Verify(
                t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Test]
        public async Task ProcessAsync_LibraryFileRenamedAfterFailedRemoval_DefersInsteadOfRetrying_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            harness.Transmission
                .Setup(t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(TransmissionDown, null));
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            harness.FileSystem.DeleteFile(Destination);
            harness.FileSystem.AddFile("VIDEO/Series/Severance/Season 02/Severance.S02E03.mkv", Length);

            await harness.ProcessAsync(torrent, placement);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.LibraryFileChanged, ("path", Destination))));
            harness.Transmission.Verify(
                t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Test]
        public async Task ProcessAsync_PolicyChangedToNeverAfterFailedRemoval_ReturnsToDoneWithoutError_Test() {
            StowageSettings immediately = WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately);
            ProcessingHarness harness = new(immediately);
            harness.Transmission
                .Setup(t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(TransmissionDown, null));
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.CleaningSource));

            await harness.ProcessAsync(torrent, placement, WithCleanup(immediately, new CleanupPolicy(CleanupKind.Never, null, null)));

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Error, Is.Null);
            harness.Transmission.Verify(
                t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Test]
        public async Task ProcessAsync_TorrentMovedToAnotherFolderBeforeCleanup_DefersRemoval_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            TorrentDto moved = torrent with { DownloadDir = "/downloads/archive" };

            await harness.ProcessAsync(moved, placement, WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.CleanupPathsChanged)));
            Assert.That(
                harness.Journal.Messages.Last(),
                Is.EqualTo("Removal postponed: the torrent's download folder or file list in Transmission no longer matches the placement"));
            VerifyNoRemoval(harness);
        }

        [Test]
        public async Task ProcessAsync_TorrentMovedOutsideDownloadDirBeforeCleanup_DefersRemoval_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            TorrentDto moved = torrent with { DownloadDir = "/mnt/other" };

            await harness.ProcessAsync(moved, placement, WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));

            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.CleanupPathsChanged)));
            VerifyNoRemoval(harness);
        }

        [Test]
        public async Task ProcessAsync_TorrentFileRenamedBeforeCleanup_DefersRemoval_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            TorrentDto renamed = TorrentBuilder.Create(EpisodeName)
                .WithFile("Severance.S02E03.1080p.WEB-DL.REPACK.mkv", Length)
                .Build();

            await harness.ProcessAsync(renamed, placement, WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.CleanupPathsChanged)));
            VerifyNoRemoval(harness);
        }

        [Test]
        public async Task ProcessAsync_UnreadableTorrentsInSnapshot_DefersRemoval_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            harness.UnreadableIds.Add(13);

            await harness.ProcessAsync(torrent, placement, WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.CleanupSnapshotIncomplete)));
            Assert.That(
                harness.Journal.Messages.Last(),
                Is.EqualTo("Removal postponed: some torrents in Transmission could not be read, so shared files cannot be ruled out"));
            VerifyNoRemoval(harness);
        }

        [Test]
        public async Task ProcessAsync_RemovalRequested_IdentifiesTorrentByHash_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            TorrentDto torrent = TorrentBuilder.Create(EpisodeName)
                .WithId(41)
                .WithHash("0a1b2c3d4e5f60718293a4b5c6d7e8f901234567")
                .WithFile(EpisodeName, Length)
                .Build();
            harness.AddTorrent(torrent);

            await harness.ProcessNewAsync(torrent);

            harness.Transmission.Verify(
                t => t.RemoveWithDataAsync(
                    harness.Settings.Transmission,
                    "0a1b2c3d4e5f60718293a4b5c6d7e8f901234567",
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Test]
        public async Task HandleRemovedAsync_SourceFilesLeft_KeepsSourceRemovedFalse_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.CleaningSource));

            await harness.PlacementProcessor.HandleRemovedAsync(placement, CancellationToken.None);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.SourceRemoved, Is.False);
            Assert.That(
                harness.Journal.Messages.Last(),
                Is.EqualTo($"Torrent removed from Transmission, source files remain: {Source}"));
        }

        [Test]
        public async Task HandleRemovedAsync_TorrentGoneAfterDeferredRemoval_MarksSourceRemoved_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            harness.Transmission
                .Setup(t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(TransmissionDown, null));
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            harness.FileSystem.DeleteFile(Source);
            await harness.ProcessAsync(torrent, placement);
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.SourceFileChanged, ("path", Source))));

            await harness.PlacementProcessor.HandleRemovedAsync(placement, CancellationToken.None);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.SourceRemoved, Is.True);
            Assert.That(placement.Error, Is.Null);
            Assert.That(harness.Journal.Messages.Last(), Is.EqualTo("Torrent removed from Transmission"));
        }

        [Test]
        public async Task ProcessAsync_TorrentRenamedInTransmission_UpdatesNameAndIdWithoutTouchingUpdatedAt_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            DateTimeOffset updatedAt = placement.UpdatedAt;
            string[] sources = placement.Files.Select(f => f.Source).ToArray();
            harness.Time.Advance(TimeSpan.FromHours(3));
            TorrentDto renamed = torrent with { Name = "Severance S02E03 (renamed)", Id = 58 };

            await harness.ProcessAsync(renamed, placement);

            Assert.That(placement.TorrentName, Is.EqualTo("Severance S02E03 (renamed)"));
            Assert.That(placement.TorrentId, Is.EqualTo(58));
            Assert.That(placement.UpdatedAt, Is.EqualTo(updatedAt));
            Assert.That(placement.Files.Select(f => f.Source), Is.EqualTo(sources));
        }
    }
}
