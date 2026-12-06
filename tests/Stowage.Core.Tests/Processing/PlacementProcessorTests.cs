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
                t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<int>(), It.IsAny<TorrentSnapshot>(), It.IsAny<CancellationToken>()),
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
                    "Names did not match the pattern of category \"Movies\": 1 file(s) placed as in the torrent.",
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
                    torrent.Id,
                    It.IsAny<TorrentSnapshot>(),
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
                t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), torrent.Id, It.IsAny<TorrentSnapshot>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [TestCase("/downloads")]
        [TestCase("//downloads//./")]
        public async Task ProcessAsync_SourceFileSharedWithAnotherTorrent_DefersRemovalOnce_Test(string otherDownloadDir) {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            TorrentDto torrent = Episode();
            TorrentDto pack = TorrentBuilder.Create("Severance.S02.Pack")
                .WithHash("0aa1b2c3d4e5f60718293a4b5c6d7e8f90a1b2c3")
                .WithFile(EpisodeName, Length)
                .Build() with { DownloadDir = otherDownloadDir };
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
                .Setup(t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<int>(), It.IsAny<TorrentSnapshot>(), It.IsAny<CancellationToken>()))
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
                t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<int>(), It.IsAny<TorrentSnapshot>(), It.IsAny<CancellationToken>()),
                Times.Exactly(2));
        }

        [Test]
        public async Task ProcessAsync_CleaningSourceAfterRecovery_RequestsRemovalAgain_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            harness.Transmission
                .SetupSequence(t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<int>(), It.IsAny<TorrentSnapshot>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(TransmissionDown, null))
                .Returns(Task.CompletedTask);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);

            Placement placement = await harness.ProcessNewAsync(torrent);
            await harness.ProcessAsync(torrent, placement);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.CleaningSource));
            Assert.That(placement.Error, Is.Null);
            Assert.That(harness.Journal.Messages.Last(), Is.EqualTo("Requested removal of the torrent from Transmission"));
        }

        [TestCase(null)]
        [TestCase("VIDEO/Series/Severance/Season 02/Renamed.mkv")]
        [TestCase("VIDEO/Other/Severance.S02E03.1080p.WEB-DL.mkv")]
        public async Task ProcessAsync_LibraryCopyDisappearsAfterFailedCleanup_KeepsSource_Test(string? newPath) {
            StowageSettings settings = WithSeries(
                TestSettings.Create(ProcessingMode.Automatic),
                c => c with { Action = FileAction.Copy, Cleanup = Immediately });
            ProcessingHarness harness = new(settings);
            harness.Transmission
                .SetupSequence(t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<int>(), It.IsAny<TorrentSnapshot>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(TransmissionDown, null))
                .Returns(Task.CompletedTask);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);

            if(newPath == null) {
                harness.FileSystem.DeleteFile(Destination);
            } else {
                harness.FileSystem.AddDirectory(newPath[..newPath.LastIndexOf('/')]);
                harness.FileSystem.MoveNoReplace(Destination, newPath);
            }

            await harness.ProcessAsync(torrent, placement);

            Assert.That(placement.Error?.Code, Is.EqualTo(TextCodes.LibraryFileChanged));
            Assert.That(harness.FileSystem.FileExists(Source), Is.True);
            harness.Transmission.Verify(
                t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<int>(), It.IsAny<TorrentSnapshot>(), It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task ProcessAsync_CurrentTorrentPathsDifferFromPlacement_DefersRemoval_Test(bool moved) {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            TorrentDto current = moved
                ? torrent with { DownloadDir = torrent.DownloadDir + "/Moved" }
                : torrent with { Files = [torrent.Files.Single() with { Path = "Renamed.mkv" }] };
            harness.Torrents[0] = current;
            harness.SeedSources(current);

            await harness.ProcessAsync(torrent, placement, WithCleanup(harness.Settings, Immediately));

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Error?.Code, Is.EqualTo(TextCodes.CleanupPathsChanged));
            VerifyNoRemoval(harness);
        }

        [Test]
        public async Task ProcessAsync_UnreadableTorrentInSnapshot_DefersRemoval_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            harness.UnreadableIds.Add(torrent.Id + 1);

            Placement placement = await harness.ProcessNewAsync(torrent);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Error?.Code, Is.EqualTo(TextCodes.CleanupSnapshotIncomplete));
            harness.Transmission.Verify(
                t => t.GetTorrentsAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()), Times.Never);
            VerifyNoRemoval(harness);
        }

        [Test]
        public async Task ProcessAsync_SettingsChangeDuringFinalSnapshot_DefersRemoval_Test() {
            StowageSettings settings = WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately);
            ProcessingHarness harness = new(settings);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            harness.Transmission
                .Setup(t => t.GetTorrentsAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .Returns(async () => {
                    await harness.SettingsRepository.SaveAsync(
                        WithCleanup(settings, new CleanupPolicy(CleanupKind.Never, null, null)), CancellationToken.None);
                    return new TorrentSnapshot([torrent], []);
                });

            Placement placement = await harness.ProcessNewAsync(torrent);

            Assert.That(placement.Error?.Code, Is.EqualTo(TextCodes.CleanupSettingsChanged));
            Assert.That(harness.FileSystem.FileExists(Source), Is.True);
            VerifyNoRemoval(harness);
        }

        [Test]
        public async Task ProcessAsync_CleanupDisabledAfterRemovalFailure_ReturnsToDone_Test() {
            ProcessingHarness harness = new(WithCleanup(TestSettings.Create(ProcessingMode.Automatic), Immediately));
            harness.Transmission
                .Setup(t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<int>(), It.IsAny<TorrentSnapshot>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(TransmissionDown, null));
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            harness.Transmission.Invocations.Clear();

            await harness.ProcessAsync(torrent, placement, TestSettings.Create(ProcessingMode.Automatic));

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Error, Is.Null);
            VerifyNoRemoval(harness);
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
        const string MismatchWarning = "Names did not match the pattern of category \"Music\": 1 file(s) placed as in the torrent.";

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
    }
}
