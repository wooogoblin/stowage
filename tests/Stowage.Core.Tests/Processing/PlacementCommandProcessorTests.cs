using Moq;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Settings;
using Stowage.Core.Tests.Fakes;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Core.Tests.Processing {
    [TestFixture]
    public class PlacementCommandProcessorTests {
        const string EpisodeName = "Severance.S02E03.1080p.WEB-DL.mkv";
        const string Source = "VIDEO/Downloads/Severance.S02E03.1080p.WEB-DL.mkv";
        const string Destination = "VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL.mkv";
        const string SecondDestination = "VIDEO/Series/Severance/Season 02/Severance.S02E04.1080p.WEB-DL.mkv";
        const long Length = 2 * TorrentBuilder.GiB;

        static TorrentDto Episode() {
            return TorrentBuilder.Create(EpisodeName).WithFile(EpisodeName, Length).Build();
        }

        static TorrentDto Season() {
            return TorrentBuilder.Create("Severance.S02.1080p.WEB-DL")
                .WithFile("Severance.S02.1080p.WEB-DL/Severance.S02E03.1080p.WEB-DL.mkv", Length)
                .WithFile("Severance.S02.1080p.WEB-DL/Severance.S02E04.1080p.WEB-DL.mkv", Length)
                .Build();
        }

        static TorrentDto Documentary() {
            return TorrentBuilder.Create("Documentary.Collection")
                .WithFile("Documentary.Collection/Part1.mkv", 3 * TorrentBuilder.GiB)
                .WithFile("Documentary.Collection/Part2.mkv", 3 * TorrentBuilder.GiB)
                .Build();
        }

        static async Task<(ProcessingHarness Harness, Placement Placement)> CreateAsync(ProcessingMode mode, TorrentDto torrent) {
            ProcessingHarness harness = new(mode);
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            return (harness, placement);
        }

        [Test]
        public async Task ProcessAsync_ApproveWithUnchangedPlan_AppliesPlan_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Approval, Episode());

            await harness.RunCommandAsync(placement, PlacementCommandKind.Approve);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source, Destination }));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] { "Torrent found", "Placing started", "Files placed: 1, skipped: 0" }));
        }

        [Test]
        public async Task ProcessAsync_ApproveWithChangedPlan_SavesNewPlanWithoutApplying_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Approval, Episode());
            StowageSettings changed = TestSettings.WithCategory(harness.Settings, "TV Shows", c => c with { Destination = "VIDEO/TV" });

            await harness.RunCommandAsync(placement, PlacementCommandKind.Approve, null, changed);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(placement.DestinationRoot, Is.EqualTo("VIDEO/TV"));
            Assert.That(
                placement.Files.Select(f => (f.Destination, f.State)),
                Is.EqualTo(new[] { ("VIDEO/TV/Severance/Season 02/Severance.S02E03.1080p.WEB-DL.mkv", PlacementFileState.Pending) }));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] { "Torrent found", "Plan has changed, approve it again" }));
        }

        [Test]
        public async Task ProcessAsync_ApproveInDryRun_IsRejectedAsUnavailable_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.DryRun, Episode());

            await harness.RunCommandAsync(placement, PlacementCommandKind.Approve);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] { "Torrent found", "Action \"Approve\" is no longer available" }));
            Assert.That(harness.Journal.Entries.Last().Level, Is.EqualTo(JournalLevel.Warning));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
        }

        [Test]
        public async Task ProcessAsync_CommandForVanishedTorrent_IsDroppedWithWarning_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Approval, Episode());
            harness.Torrents.Clear();

            await harness.RunCommandAsync(placement, PlacementCommandKind.Approve);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] { "Torrent found", "Torrent is no longer in Transmission, action \"Approve\" cancelled" }));
            Assert.That(harness.Journal.Entries.Last().Level, Is.EqualTo(JournalLevel.Warning));
        }

        [Test]
        public void ProcessAsync_CommandForUnknownPlacement_IsIgnored_Test() {
            ProcessingHarness harness = new(ProcessingMode.Approval);

            Assert.DoesNotThrowAsync(() => harness.CommandProcessor.ProcessAsync(
                new PlacementCommand(Guid.NewGuid(), PlacementCommandKind.Approve, null),
                new TorrentSnapshot([], []),
                harness.Settings,
                CancellationToken.None));

            Assert.That(harness.Journal.Entries, Is.Empty);
        }

        [Test]
        public async Task ProcessAsync_AssignCategoryInApprovalMode_ReplansWithoutApplying_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Approval, Documentary());
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Unclassified));
            Guid movies = TestSettings.Category(harness.Settings, "Movies").Id;

            await harness.RunCommandAsync(placement, PlacementCommandKind.AssignCategory, movies);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(placement.ManualCategoryId, Is.EqualTo(movies));
            Assert.That(placement.CategoryId, Is.EqualTo(movies));
            Assert.That(placement.Reason, Is.EqualTo(new LocalizedText(TextCodes.CategoryChosenManually)));
            Assert.That(placement.Error, Is.Null);
            Assert.That(
                placement.Files.Select(f => f.Destination),
                Is.EqualTo(new[] {
                    "VIDEO/Movies/Documentary.Collection/Part1.mkv",
                    "VIDEO/Movies/Documentary.Collection/Part2.mkv"
                }));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] {
                    "Torrent found",
                    "The path template of category \"Movies\" did not fully match: 2 file(s) kept the original folders.",
                    "Category chosen manually: Movies"
                }));
        }

        [Test]
        public async Task ProcessAsync_AssignCategoryInAutomaticMode_AppliesPlan_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Automatic, Documentary());
            Guid movies = TestSettings.Category(harness.Settings, "Movies").Id;

            await harness.RunCommandAsync(placement, PlacementCommandKind.AssignCategory, movies);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] {
                    "Torrent found",
                    "The path template of category \"Movies\" did not fully match: 2 file(s) kept the original folders.",
                    "Category chosen manually: Movies",
                    "Placing started",
                    "Files placed: 2, skipped: 0"
                }));
        }

        [Test]
        public async Task ProcessAsync_AssignUnknownCategory_IsRejectedAsUnavailable_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Approval, Documentary());

            await harness.RunCommandAsync(placement, PlacementCommandKind.AssignCategory, Guid.NewGuid());

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Unclassified));
            Assert.That(placement.ManualCategoryId, Is.Null);
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] { "Torrent found", "Action \"Choose category\" is no longer available" }));
        }

        [Test]
        public async Task ProcessAsync_RetryFailedPlacementWithoutFilesOnDisk_ResetsErrorAndReplans_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Approval, Episode());
            harness.FileSystem.AddFile(Destination, 1234);
            await harness.RunCommandAsync(placement, PlacementCommandKind.Approve);
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Failed));
            harness.FileSystem.DeleteFile(Destination);
            Guid oldFileId = placement.Files.Single().Id;

            await harness.RunCommandAsync(placement, PlacementCommandKind.Retry);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(placement.Error, Is.Null);
            Assert.That(placement.Files.Single().State, Is.EqualTo(PlacementFileState.Pending));
            Assert.That(placement.Files.Single().Id, Is.Not.EqualTo(oldFileId));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
        }

        [Test]
        public async Task ProcessAsync_RetryFailedPlacementWithInstalledFiles_ContinuesApplying_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Approval, Season());
            harness.FileSystem.AddFile(SecondDestination, 1234);
            await harness.RunCommandAsync(placement, PlacementCommandKind.Approve);
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Failed));
            Assert.That(
                placement.Files.Select(f => f.State),
                Is.EqualTo(new[] { PlacementFileState.Installed, PlacementFileState.Pending }));
            harness.FileSystem.DeleteFile(SecondDestination);

            await harness.RunCommandAsync(placement, PlacementCommandKind.Retry);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Error, Is.Null);
            Assert.That(placement.Files.Select(f => f.State), Is.All.EqualTo(PlacementFileState.Installed));
            Assert.That(harness.FileSystem.FileExists(SecondDestination), Is.True);
            Assert.That(harness.FileSystem.Calls.Count(c => c.StartsWith("CreateHardLink")), Is.EqualTo(2));
        }

        [Test]
        public async Task ProcessAsync_RetryAfterDestinationFixed_ReplansAndNextPassPlacesFiles_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            harness.FileSystem.RemoveDirectory("VIDEO/Series");
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Failed));
            StowageSettings fixedSettings = TestSettings.WithCategory(harness.Settings, "TV Shows", c => c with { Destination = "VIDEO/TV" });
            harness.FileSystem.AddDirectory("VIDEO/TV");

            await harness.RunCommandAsync(placement, PlacementCommandKind.Retry, null, fixedSettings);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(placement.DestinationRoot, Is.EqualTo("VIDEO/TV"));

            await harness.ProcessAsync(torrent, placement, fixedSettings);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(
                harness.FileSystem.Paths,
                Is.EqualTo(new[] { Source, "VIDEO/TV/Severance/Season 02/Severance.S02E03.1080p.WEB-DL.mkv" }));
        }

        [Test]
        public async Task ProcessAsync_Ignore_MarksPlacementIgnored_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Approval, Episode());
            harness.Time.Advance(TimeSpan.FromMinutes(5));

            await harness.RunCommandAsync(placement, PlacementCommandKind.Ignore);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Ignored));
            Assert.That(placement.UpdatedAt, Is.EqualTo(harness.Time.GetUtcNow()));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] { "Torrent found", "Torrent ignored manually" }));
            Assert.That(harness.Placements.SaveCount, Is.EqualTo(1));
        }

        [Test]
        public async Task ProcessAsync_RollbackOfDonePlacement_RemovesLibraryFiles_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Approval, Episode());
            await harness.RunCommandAsync(placement, PlacementCommandKind.Approve);

            await harness.RunCommandAsync(placement, PlacementCommandKind.Rollback);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.RolledBack));
            Assert.That(placement.Files.Single().State, Is.EqualTo(PlacementFileState.RolledBack));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
            Assert.That(harness.Journal.Messages.Last(), Is.EqualTo("Rolled back"));
        }

        [Test]
        public async Task ProcessAsync_RollbackWhenSourceIsGone_FailsPlacementAndKeepsLibraryFile_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Approval, Episode());
            await harness.RunCommandAsync(placement, PlacementCommandKind.Approve);
            harness.FileSystem.DeleteFile(Source);

            await harness.RunCommandAsync(placement, PlacementCommandKind.Rollback);

            string error = $"Source is gone, rolling back would delete the only copy: {Source}";
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Failed));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.RollbackSingleCopy, ("path", Source))));
            Assert.That(harness.FileSystem.FileExists(Destination), Is.True);
            Assert.That(harness.Journal.Messages.Last(), Is.EqualTo($"Rollback failed: {error}"));
            Assert.That(harness.Journal.Entries.Last().Level, Is.EqualTo(JournalLevel.Error));
        }

        [Test]
        public async Task ProcessAsync_RollbackWhenTorrentIsGone_RemovesLibraryFiles_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Automatic, Episode());
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            harness.Torrents.Clear();

            await harness.RunCommandAsync(placement, PlacementCommandKind.Rollback);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.RolledBack));
            Assert.That(placement.Files.Single().State, Is.EqualTo(PlacementFileState.RolledBack));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
            Assert.That(harness.Journal.Messages.Last(), Is.EqualTo("Rolled back"));
        }

        [Test]
        public async Task ProcessAsync_ApproveWhileTorrentIsVerifying_CancelsWithWarning_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Approval, Episode());
            harness.Torrents[0] = harness.Torrents[0] with { Status = TorrentStatus.Verifying };

            await harness.RunCommandAsync(placement, PlacementCommandKind.Approve);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(placement.Files.Single().State, Is.EqualTo(PlacementFileState.Pending));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] {
                    "Torrent found",
                    "Torrent is incomplete or being verified in Transmission, action \"Approve\" cancelled"
                }));
            Assert.That(harness.Journal.Entries.Last().Level, Is.EqualTo(JournalLevel.Warning));
        }

        [Test]
        public async Task ProcessAsync_RetryWhileTorrentIsIncomplete_CancelsWithWarning_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Approval, Episode());
            harness.FileSystem.AddFile(Destination, 1234);
            await harness.RunCommandAsync(placement, PlacementCommandKind.Approve);
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Failed));
            harness.FileSystem.DeleteFile(Destination);
            harness.Torrents[0] = harness.Torrents[0] with { Status = TorrentStatus.Verifying };

            await harness.RunCommandAsync(placement, PlacementCommandKind.Retry);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Failed));
            Assert.That(
                harness.Journal.Messages.Last(),
                Is.EqualTo("Torrent is incomplete or being verified in Transmission, action \"Retry\" cancelled"));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
        }

        [Test]
        public async Task ProcessAsync_AssignCategoryInAutomaticModeWhileTorrentIsVerifying_PlansWithoutApplying_Test() {
            (ProcessingHarness harness, Placement placement) = await CreateAsync(ProcessingMode.Automatic, Documentary());
            Guid movies = TestSettings.Category(harness.Settings, "Movies").Id;
            harness.Torrents[0] = harness.Torrents[0] with { Status = TorrentStatus.Verifying };

            await harness.RunCommandAsync(placement, PlacementCommandKind.AssignCategory, movies);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(placement.CategoryId, Is.EqualTo(movies));
            Assert.That(placement.Files.Select(f => f.State), Is.All.EqualTo(PlacementFileState.Pending));
            Assert.That(
                harness.FileSystem.Paths,
                Is.EqualTo(new[] { "VIDEO/Downloads/Documentary.Collection/Part1.mkv", "VIDEO/Downloads/Documentary.Collection/Part2.mkv" }));
            Assert.That(harness.Journal.Messages.Last(), Is.EqualTo("Category chosen manually: Movies"));
        }

        [Test]
        public async Task ProcessAsync_MovePlanChangedToHardlink_RequiresSecondApproveAndKeepsTorrent_Test() {
            StowageSettings move = TestSettings.WithCategory(
                TestSettings.Create(ProcessingMode.Approval),
                "TV Shows",
                c => c with { Action = FileAction.Move });
            ProcessingHarness harness = new(move);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            Assert.That(placement.Action, Is.EqualTo(FileAction.Move));
            StowageSettings hardlink = TestSettings.WithCategory(
                move,
                "TV Shows",
                c => c with { Action = FileAction.Hardlink, Cleanup = new CleanupPolicy(CleanupKind.Never, null, null) });

            await harness.RunCommandAsync(placement, PlacementCommandKind.Approve, null, hardlink);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(placement.Action, Is.EqualTo(FileAction.Hardlink));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
            Assert.That(harness.Journal.Messages.Last(), Is.EqualTo("Plan has changed, approve it again"));

            await harness.RunCommandAsync(placement, PlacementCommandKind.Approve, null, hardlink);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source, Destination }));
            harness.Transmission.Verify(
                t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }
    }
}
