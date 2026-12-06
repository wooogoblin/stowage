using Moq;
using Stowage.Core.Execution;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Settings;
using Stowage.Core.Tests.Fakes;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Core.Tests.Processing {
    [TestFixture]
    public class ScanProcessorTests {
        const string EpisodeName = "Severance.S02E03.1080p.WEB-DL.mkv";
        const string Source = "VIDEO/Downloads/Severance.S02E03.1080p.WEB-DL.mkv";
        const string Destination = "VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL.mkv";
        const long Length = 2 * TorrentBuilder.GiB;
        const string InternalErrorText = "Internal error: InvalidOperationException: CreateDirectory failed";

        static readonly LocalizedText TransmissionDown = new(TextCodes.TransmissionUnavailable, ("error", "Connection refused"));
        static readonly LocalizedText InternalError = new(
            TextCodes.InternalError,
            ("type", "InvalidOperationException"),
            ("error", "CreateDirectory failed"));

        static TorrentDto Episode() {
            return TorrentBuilder.Create(EpisodeName).WithFile(EpisodeName, Length).Build();
        }

        static TorrentDto Andor() {
            return TorrentBuilder.Create("Andor.S01E01.1080p.WEB-DL.mkv")
                .WithId(2)
                .WithHash("5d41402abc4b2a76b9719d911017c592aabbccdd")
                .WithFile("Andor.S01E01.1080p.WEB-DL.mkv", 3 * TorrentBuilder.GiB)
                .Build();
        }

        static Task RunAsync(ProcessingHarness harness) {
            return harness.ScanProcessor.RunAsync(CancellationToken.None);
        }

        static Placement AddExisting(ProcessingHarness harness, PlacementStatus status, DateTimeOffset? updatedAt = null) {
            TorrentDto torrent = Episode();
            Guid placementId = Guid.NewGuid();
            Placement placement = new() {
                Id = placementId,
                TorrentHash = torrent.Hash,
                TorrentAddedAt = torrent.AddedAt,
                TorrentId = torrent.Id,
                TorrentName = torrent.Name,
                Status = status,
                CoversAllFiles = true,
                DestinationRoot = "VIDEO/Series",
                CreatedAt = harness.Time.GetUtcNow(),
                UpdatedAt = updatedAt ?? harness.Time.GetUtcNow(),
                Files = [
                    new PlacementFile {
                        Id = Guid.NewGuid(),
                        PlacementId = placementId,
                        Source = Source,
                        Destination = Destination,
                        Length = Length,
                        State = PlacementFileState.Installed
                    }
                ]
            };
            harness.Placements.Items.Add(placement);
            return placement;
        }

        [Test]
        public async Task RunAsync_TransmissionUnavailable_MarksStateAndStopsPass_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            harness.Transmission
                .Setup(t => t.GetTorrentsAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(TransmissionDown, null));
            harness.Queue.Enqueue(new PlacementCommand(Guid.NewGuid(), PlacementCommandKind.Approve, null));

            await RunAsync(harness);

            Assert.That(harness.State.TransmissionConnected, Is.False);
            Assert.That(harness.State.TransmissionError, Is.EqualTo(TransmissionDown));
            Assert.That(harness.State.TransmissionVersion, Is.Null);
            Assert.That(harness.State.LastScanAt, Is.Null);
            Assert.That(harness.Placements.Items, Is.Empty);
        }

        [Test]
        public async Task RunAsync_TransmissionUnavailable_KeepsQueuedCommands_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            harness.Transmission
                .Setup(t => t.GetTorrentsAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(TransmissionDown, null));
            Guid placementId = Guid.NewGuid();
            harness.Queue.Enqueue(new PlacementCommand(placementId, PlacementCommandKind.Approve, null));

            await RunAsync(harness);

            Assert.That(harness.Queue.FindQueued(placementId), Is.EqualTo(PlacementCommandKind.Approve));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task RunAsync_TransmissionUnavailable_ProcessesLocalRollback_Test(bool interrupted) {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            Placement placement = await harness.ProcessNewAsync(torrent);
            harness.Transmission
                .Setup(t => t.GetTorrentsAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(TransmissionDown, null));
            if(interrupted) {
                placement.Status = PlacementStatus.RollingBack;
            } else {
                harness.Queue.Enqueue(new PlacementCommand(placement.Id, PlacementCommandKind.Rollback, null));
            }

            await RunAsync(harness);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.RolledBack));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
        }

        [Test]
        public async Task RunAsync_TransmissionRecovers_ClearsErrorAndStoresVersionAndScanTime_Test() {
            ProcessingHarness harness = new(ProcessingMode.DryRun);
            harness.State.TransmissionError = TransmissionDown;
            harness.State.TransmissionConnected = false;

            await RunAsync(harness);

            Assert.That(harness.State.TransmissionConnected, Is.True);
            Assert.That(harness.State.TransmissionError, Is.Null);
            Assert.That(harness.State.TransmissionVersion, Is.EqualTo("4.0.6"));
            Assert.That(harness.State.LastScanAt, Is.EqualTo(harness.Time.GetUtcNow()));
            Assert.That(harness.State.NextScanAt, Is.Null);
        }

        [Test]
        public async Task RunAsync_Pass_UsesConnectionFromSettings_Test() {
            ProcessingHarness harness = new(ProcessingMode.DryRun);

            await RunAsync(harness);

            harness.Transmission.Verify(
                t => t.GetTorrentsAsync(
                    It.Is<TransmissionConnection>(c => c == harness.Settings.Transmission),
                    It.IsAny<CancellationToken>()),
                Times.Once);
            harness.Transmission.Verify(
                t => t.GetVersionAsync(
                    It.Is<TransmissionConnection>(c => c == harness.Settings.Transmission),
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        [Test]
        public async Task RunAsync_SecondPass_DoesNotAskVersionAgain_Test() {
            ProcessingHarness harness = new(ProcessingMode.DryRun);

            await RunAsync(harness);
            await RunAsync(harness);

            harness.Transmission.Verify(t => t.GetVersionAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Test]
        public async Task RunAsync_VersionRequestFails_PassContinuesWithoutVersion_Test() {
            ProcessingHarness harness = new(ProcessingMode.DryRun);
            harness.Transmission
                .Setup(t => t.GetVersionAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new TransmissionException(new LocalizedText(TextCodes.TransmissionInvalidResponse), null));
            harness.AddTorrent(Episode());

            await RunAsync(harness);

            Assert.That(harness.State.TransmissionConnected, Is.True);
            Assert.That(harness.State.TransmissionVersion, Is.Null);
            Assert.That(harness.Placements.Items, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task RunAsync_DryRun_CreatesPlansForCompleteTorrentsAndTouchesNoFiles_Test() {
            ProcessingHarness harness = new(ProcessingMode.DryRun);
            TorrentDto downloading = TorrentBuilder.Create("Dune.Part.Two.2024.2160p.WEB-DL.mkv")
                .WithHash("1111111111111111111111111111111111111111")
                .WithStatus(TorrentStatus.Downloading)
                .WithPercentDone(0.35)
                .WithFile("Dune.Part.Two.2024.2160p.WEB-DL.mkv", 40 * TorrentBuilder.GiB, bytesCompleted: 14 * TorrentBuilder.GiB)
                .Build();
            harness.AddTorrent(Episode());
            harness.AddTorrent(downloading);

            await RunAsync(harness);

            Assert.That(harness.Placements.Items.Select(p => (p.TorrentName, p.Status)), Is.EqualTo(new[] { (EpisodeName, PlacementStatus.Planned) }));
            Assert.That(harness.FileSystem.Calls, Is.Empty);
            Assert.That(harness.Journal.Messages, Is.EqualTo(new[] { "Torrent found" }));
        }

        [Test]
        public async Task RunAsync_AutomaticMode_AppliesEveryCompleteTorrent_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            harness.AddTorrent(Episode());
            harness.AddTorrent(Andor());

            await RunAsync(harness);

            Assert.That(harness.Placements.Items.Select(p => p.Status), Is.All.EqualTo(PlacementStatus.Done));
            Assert.That(
                harness.FileSystem.Paths,
                Is.EqualTo(new[] {
                    "VIDEO/Downloads/Andor.S01E01.1080p.WEB-DL.mkv",
                    Source,
                    "VIDEO/Series/Andor/Season 01/Andor.S01E01.1080p.WEB-DL.mkv",
                    Destination
                }));
        }

        [Test]
        public void RunAsync_ErrorInOneTorrent_FailsItsPlacementAndContinuesWithOthers_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            harness.AddTorrent(Episode());
            harness.AddTorrent(Andor());
            harness.FileSystem.FailOn("CreateDirectory", "VIDEO/Series/Severance/Season 02", new InvalidOperationException("CreateDirectory failed"));

            Assert.DoesNotThrowAsync(() => RunAsync(harness));

            Placement broken = harness.Placements.Items.Single(p => p.TorrentName == EpisodeName);
            Placement healthy = harness.Placements.Items.Single(p => p.TorrentName != EpisodeName);
            Assert.That(broken.Status, Is.EqualTo(PlacementStatus.Failed));
            Assert.That(broken.Error, Is.EqualTo(InternalError));
            Assert.That(healthy.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] {
                    "Torrent found",
                    "Placing started",
                    InternalErrorText,
                    "Torrent found",
                    "Placing started",
                    "Files placed: 1, skipped: 0"
                }));
            Assert.That(harness.Journal.Entries[2].Level, Is.EqualTo(JournalLevel.Error));
            Assert.That(harness.Journal.Entries[2].PlacementId, Is.EqualTo(broken.Id));
            Assert.That(harness.State.LastScanAt, Is.EqualTo(harness.Time.GetUtcNow()));
        }

        [Test]
        public async Task RunAsync_QueuedCommand_IsExecutedBeforeTorrentsAreProcessed_Test() {
            ProcessingHarness harness = new(ProcessingMode.Approval);
            harness.AddTorrent(Episode());
            await RunAsync(harness);
            Placement placement = harness.Placements.Items.Single();
            harness.Queue.Enqueue(new PlacementCommand(placement.Id, PlacementCommandKind.Approve, null, placement.GetPlanVersion()));

            await RunAsync(harness);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(harness.Queue.FindQueued(placement.Id), Is.Null);
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] { "Torrent found", "Placing started", "Files placed: 1, skipped: 0" }));
        }

        [Test]
        public async Task RunAsync_SettingsChangeWhileWaitingForTransmission_RejectsOldMoveApproval_Test() {
            StowageSettings settings = TestSettings.WithCategory(
                TestSettings.Create(ProcessingMode.Approval), "TV Shows", category => category with { Action = FileAction.Move });
            ProcessingHarness harness = new(settings);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            await RunAsync(harness);
            Placement placement = harness.Placements.Items.Single();
            TaskCompletionSource<TorrentSnapshot> response = new(TaskCreationOptions.RunContinuationsAsynchronously);
            harness.Transmission
                .Setup(t => t.GetTorrentsAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .Returns(response.Task);

            Task scan = RunAsync(harness);
            await harness.SettingsRepository.SaveAsync(
                TestSettings.WithCategory(settings, "TV Shows", category => category with {
                    Action = FileAction.Hardlink,
                    Cleanup = new CleanupPolicy(CleanupKind.Never, null, null)
                }), CancellationToken.None);
            harness.Queue.Enqueue(new PlacementCommand(
                placement.Id, PlacementCommandKind.Approve, null, placement.GetPlanVersion()));
            response.SetResult(new TorrentSnapshot([torrent], []));
            await scan;

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(placement.Action, Is.EqualTo(FileAction.Hardlink));
            Assert.That(harness.FileSystem.Paths, Is.EqualTo(new[] { Source }));
            harness.Transmission.Verify(
                t => t.RemoveWithDataAsync(
                    It.IsAny<TransmissionConnection>(), It.IsAny<int>(), It.IsAny<TorrentSnapshot>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Test]
        public async Task RunAsync_CleanupChangesDuringFirstApproval_RequiresNewApprovalOfSecondPlan_Test() {
            StowageSettings settings = TestSettings.WithCategory(
                TestSettings.Create(ProcessingMode.Approval), "TV Shows", category => category with { Action = FileAction.Copy });
            ProcessingHarness harness = new(settings);
            TorrentDto first = Episode();
            TorrentDto second = Andor();
            harness.AddTorrent(first);
            harness.AddTorrent(second);
            await RunAsync(harness);
            Placement placed = harness.Placements.Items.Single(p => p.TorrentHash == first.Hash);
            Placement pending = harness.Placements.Items.Single(p => p.TorrentHash == second.Hash);
            Guid? oldPlan = pending.GetPlanVersion();
            harness.Queue.Enqueue(new PlacementCommand(placed.Id, PlacementCommandKind.Approve, null, placed.GetPlanVersion()));
            harness.Queue.Enqueue(new PlacementCommand(pending.Id, PlacementCommandKind.Approve, null, oldPlan));
            harness.FileSystem.AfterOperation(nameof(ILibraryFileSystem.CopyAsync), () => {
                StowageSettings changed = TestSettings.WithCategory(settings, "TV Shows", category => category with {
                    Cleanup = new CleanupPolicy(CleanupKind.Immediately, null, null)
                });
                _ = harness.SettingsRepository.SaveAsync(changed, CancellationToken.None);
            });

            await RunAsync(harness);

            Assert.That(pending.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(pending.GetPlanVersion(), Is.Not.EqualTo(oldPlan));
            Assert.That(pending.PlannedCleanup?.Kind, Is.EqualTo(CleanupKind.Immediately));
            harness.Transmission.Verify(
                t => t.RemoveWithDataAsync(
                    It.IsAny<TransmissionConnection>(), second.Id, It.IsAny<TorrentSnapshot>(), It.IsAny<CancellationToken>()),
                Times.Never);
        }

        [Test]
        public async Task RunAsync_ApprovalWhileTorrentIsVerifying_DefersUntilComplete_Test() {
            ProcessingHarness harness = new(ProcessingMode.Approval);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            await RunAsync(harness);
            Placement placement = harness.Placements.Items.Single();
            harness.Queue.Enqueue(new PlacementCommand(placement.Id, PlacementCommandKind.Approve, null, placement.GetPlanVersion()));
            harness.Torrents[0] = torrent with { Status = TorrentStatus.Verifying };

            await RunAsync(harness);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(harness.FileSystem.FileExists(Destination), Is.False);
            Assert.That(harness.Queue.FindQueued(placement.Id), Is.EqualTo(PlacementCommandKind.Approve));
            harness.Torrents[0] = torrent;

            await RunAsync(harness);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(harness.Queue.FindQueued(placement.Id), Is.Null);
        }

        [Test]
        public async Task RunAsync_VerificationStartsAfterScanSnapshot_DefersApproval_Test() {
            ProcessingHarness harness = new(ProcessingMode.Approval);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            await RunAsync(harness);
            Placement placement = harness.Placements.Items.Single();
            harness.Queue.Enqueue(new PlacementCommand(placement.Id, PlacementCommandKind.Approve, null, placement.GetPlanVersion()));
            harness.Transmission
                .Setup(t => t.GetTorrentAsync(harness.Settings.Transmission, torrent.Hash, CancellationToken.None))
                .ReturnsAsync(new TorrentSnapshot([torrent with { Status = TorrentStatus.Verifying }], []));

            await RunAsync(harness);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Planned));
            Assert.That(harness.FileSystem.FileExists(Destination), Is.False);
            Assert.That(harness.Queue.FindQueued(placement.Id), Is.EqualTo(PlacementCommandKind.Approve));
        }

        [Test]
        public async Task RunAsync_TorrentRenamedAfterPlacement_UpdatesNameAndKeepsRecordedPaths_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            TorrentDto torrent = Episode();
            harness.AddTorrent(torrent);
            await RunAsync(harness);
            Placement placement = harness.Placements.Items.Single();
            string renamed = "Severance.S02E03.Renamed.mkv";
            harness.Torrents[0] = torrent with {
                Name = renamed,
                Files = [torrent.Files.Single() with { Path = renamed }]
            };

            await RunAsync(harness);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.TorrentName, Is.EqualTo(renamed));
            Assert.That(placement.Files.Single().Source, Is.EqualTo(Source));
        }

        [Test]
        public async Task RunAsync_ErrorInCommand_FailsPlacementAndContinues_Test() {
            ProcessingHarness harness = new(ProcessingMode.Approval);
            harness.AddTorrent(Episode());
            await RunAsync(harness);
            Placement placement = harness.Placements.Items.Single();
            harness.Queue.Enqueue(new PlacementCommand(placement.Id, PlacementCommandKind.Approve, null, placement.GetPlanVersion()));
            harness.FileSystem.FailOn("CreateDirectory", "VIDEO/Series/Severance/Season 02", new InvalidOperationException("CreateDirectory failed"));

            Assert.DoesNotThrowAsync(() => RunAsync(harness));

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Failed));
            Assert.That(placement.Error, Is.EqualTo(InternalError));
            Assert.That(harness.Journal.Messages.Last(), Is.EqualTo(InternalErrorText));
            Assert.That(harness.State.LastScanAt, Is.EqualTo(harness.Time.GetUtcNow()));
        }

        [Test]
        public void RunAsync_CancellationDuringProcessing_PropagatesAndKeepsStatus_Test() {
            StowageSettings settings = TestSettings.WithCategory(
                TestSettings.Create(ProcessingMode.Automatic),
                "TV Shows",
                c => c with { Cleanup = new CleanupPolicy(CleanupKind.Immediately, null, null) });
            ProcessingHarness harness = new(settings);
            harness.Transmission
                .Setup(t => t.RemoveWithDataAsync(It.IsAny<TransmissionConnection>(), It.IsAny<int>(), It.IsAny<TorrentSnapshot>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new OperationCanceledException());
            harness.AddTorrent(Episode());

            Assert.ThrowsAsync<OperationCanceledException>(() => RunAsync(harness));

            Assert.That(harness.Placements.Items.Single().Status, Is.EqualTo(PlacementStatus.CleaningSource));
            Assert.That(harness.Placements.Items.Single().Error, Is.Null);
            Assert.That(harness.State.LastScanAt, Is.Null);
        }

        [Test]
        public async Task RunAsync_TorrentReaddedWithNewAddDate_CreatesNewPlacement_Test() {
            ProcessingHarness harness = new(ProcessingMode.DryRun);
            Placement old = AddExisting(harness, PlacementStatus.Done);
            old.TorrentAddedAt = old.TorrentAddedAt.AddDays(-30);
            harness.AddTorrent(Episode());

            await RunAsync(harness);

            Assert.That(harness.Placements.Items, Has.Count.EqualTo(2));
            Assert.That(
                harness.Placements.Items.Select(p => p.Status),
                Is.EquivalentTo(new[] { PlacementStatus.Done, PlacementStatus.Planned }));
        }

        [TestCase(PlacementStatus.Unclassified)]
        [TestCase(PlacementStatus.Planned)]
        public async Task RunAsync_TorrentVanishedBeforeApply_DeletesPlacementAndLogs_Test(PlacementStatus status) {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            AddExisting(harness, status);

            await RunAsync(harness);

            Assert.That(harness.Placements.Items, Is.Empty);
            Assert.That(harness.Journal.Messages, Is.EqualTo(new[] { "Torrent disappeared from Transmission before placing" }));
            Assert.That(harness.Journal.Entries.Single().Level, Is.EqualTo(JournalLevel.Info));
            Assert.That(harness.Journal.Entries.Single().PlacementId, Is.Null);
            Assert.That(harness.Journal.Entries.Single().TorrentName, Is.EqualTo(EpisodeName));
        }

        [Test]
        public async Task RunAsync_TorrentVanishedDuringApply_FailsPlacement_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            Placement placement = AddExisting(harness, PlacementStatus.Applying);

            await RunAsync(harness);

            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Failed));
            Assert.That(placement.Error, Is.EqualTo(new LocalizedText(TextCodes.RemovedWhileProcessing)));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] { "Placing stopped: Torrent was removed from Transmission while processing" }));
            Assert.That(harness.Journal.Entries.Single().Level, Is.EqualTo(JournalLevel.Error));
        }

        [Test]
        public async Task RunAsync_TorrentVanishedWhileCleaningSource_MarksSourceRemoved_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            Placement placement = AddExisting(harness, PlacementStatus.CleaningSource);
            placement.Error = TransmissionDown;

            await RunAsync(harness);

            Assert.That(placement.SourceRemoved, Is.True);
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(placement.Error, Is.Null);
            Assert.That(harness.Journal.Messages, Is.EqualTo(new[] { "Torrent removed from Transmission" }));
            Assert.That(harness.Journal.Entries.Single().Level, Is.EqualTo(JournalLevel.Info));
            Assert.That(harness.Journal.Entries.Single().PlacementId, Is.EqualTo(placement.Id));
        }

        [TestCase(PlacementStatus.CleaningSource)]
        [TestCase(PlacementStatus.Planned)]
        [TestCase(PlacementStatus.Applying)]
        public async Task RunAsync_TorrentUnreadable_KeepsPlacementUntouched_Test(PlacementStatus status) {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            Placement placement = AddExisting(harness, status);
            harness.UnreadableIds.Add(placement.TorrentId);

            await RunAsync(harness);

            Assert.That(harness.Placements.Items, Is.EqualTo(new[] { placement }));
            Assert.That(placement.Status, Is.EqualTo(status));
            Assert.That(placement.SourceRemoved, Is.False);
            Assert.That(harness.Journal.Entries, Is.Empty);
        }

        [Test]
        public async Task RunAsync_UnreadableTorrentOldDonePlacement_IsNotDeletedByRetention_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            Placement old = AddExisting(harness, PlacementStatus.Done, harness.Time.GetUtcNow().AddDays(-400));
            harness.UnreadableIds.Add(old.TorrentId);

            await RunAsync(harness);

            Assert.That(harness.Placements.Items, Is.EqualTo(new[] { old }));
        }

        [Test]
        public async Task RunAsync_TorrentVanishedButSourceFilesRemain_RecordsMissingTorrent_Test() {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            Placement placement = AddExisting(harness, PlacementStatus.CleaningSource);
            harness.FileSystem.AddFile(Source, Length);

            await RunAsync(harness);

            Assert.That(placement.SourceRemoved, Is.False);
            Assert.That(placement.TorrentPresent, Is.False);
            Assert.That(placement.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(
                harness.Journal.Messages,
                Is.EqualTo(new[] { $"Torrent removed from Transmission, source files remain: {Source}" }));
            Assert.That(harness.Journal.Entries.Single().Level, Is.EqualTo(JournalLevel.Warning));
        }

        [TestCase(PlacementStatus.Done)]
        [TestCase(PlacementStatus.Failed)]
        [TestCase(PlacementStatus.Ignored)]
        [TestCase(PlacementStatus.RolledBack)]
        public async Task RunAsync_TorrentVanishedAfterFinishedPlacement_LeavesPlacementUntouched_Test(PlacementStatus status) {
            ProcessingHarness harness = new(ProcessingMode.Automatic);
            Placement placement = AddExisting(harness, status);

            await RunAsync(harness);

            Assert.That(placement.Status, Is.EqualTo(status));
            Assert.That(placement.TorrentPresent, Is.False);
            Assert.That(placement.SourceRemoved, Is.EqualTo(status == PlacementStatus.Done));
            Assert.That(harness.Placements.Items, Has.Count.EqualTo(1));
            Assert.That(harness.Journal.Entries, Is.Empty);
        }

        [Test]
        public async Task RunAsync_OldRecords_AreDeletedAccordingToRetention_Test() {
            ProcessingHarness harness = new(ProcessingMode.DryRun);
            DateTimeOffset now = harness.Time.GetUtcNow();
            Placement oldVanished = AddExisting(harness, PlacementStatus.Done, now.AddDays(-100));
            Placement recentVanished = AddExisting(harness, PlacementStatus.Ignored, now.AddDays(-10));
            recentVanished.TorrentHash = "3333333333333333333333333333333333333333";
            Placement oldButPresent = AddExisting(harness, PlacementStatus.Done, now.AddDays(-100));
            oldButPresent.TorrentHash = "4444444444444444444444444444444444444444";
            TorrentDto present = TorrentBuilder.Create(EpisodeName).WithHash(oldButPresent.TorrentHash).WithFile(EpisodeName, Length).Build();
            oldButPresent.TorrentAddedAt = present.AddedAt;
            harness.AddTorrent(present);
            await harness.Journal.AddAsync(
                new JournalEntry(Guid.NewGuid(), now.AddDays(-91), JournalLevel.Info, null, EpisodeName, new LocalizedText(TextCodes.TorrentFound)),
                CancellationToken.None);
            await harness.Journal.AddAsync(
                new JournalEntry(Guid.NewGuid(), now.AddDays(-5), JournalLevel.Info, null, EpisodeName, new LocalizedText(TextCodes.RollbackDone)),
                CancellationToken.None);

            await RunAsync(harness);

            Assert.That(harness.Placements.Items, Does.Not.Contain(oldVanished));
            Assert.That(harness.Placements.Items, Does.Contain(recentVanished));
            Assert.That(harness.Placements.Items, Does.Contain(oldButPresent));
            Assert.That(harness.Journal.Messages, Is.EqualTo(new[] { "Rolled back" }));
        }
    }
}
