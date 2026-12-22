using Stowage.Core.Facades;
using Stowage.Core.Facades.Models;
using Stowage.Core.Journal;
using Stowage.Core.Placements;
using Stowage.Core.Planning;
using Stowage.Core.Processing;
using Stowage.Core.Settings;
using Stowage.Core.Tests.Fakes;
using Stowage.Core.Texts;
using Stowage.Core.Validation;

namespace Stowage.Core.Tests.Facades {
    [TestFixture]
    public class PlacementFacadeTests {
        static readonly Guid PlacementId = new("7a1c0e52-9d3b-4c6e-8f21-5b4a3c2d1e00");
        static readonly DateTimeOffset UpdatedAt = new(2026, 12, 1, 11, 30, 0, TimeSpan.Zero);

        InMemoryPlacementRepository placements = null!;
        InMemoryJournalRepository journal = null!;
        PlacementCommandQueue queue = null!;
        StowageSettings settings = null!;
        Guid seriesId;

        PlacementFacade CreateFacade(ProcessingMode mode) {
            settings = TestSettings.Create(mode);
            seriesId = TestSettings.Category(settings, "TV Shows").Id;
            return new PlacementFacade(placements, new InMemorySettingsRepository(settings), journal, queue);
        }

        [SetUp]
        public void SetUp() {
            placements = new InMemoryPlacementRepository();
            journal = new InMemoryJournalRepository();
            queue = new PlacementCommandQueue();
        }

        Placement AddPlacement(PlacementStatus status, Guid? id = null, DateTimeOffset? updatedAt = null) {
            Guid placementId = id ?? PlacementId;
            Placement placement = new() {
                Id = placementId,
                TorrentHash = "9f3c1d2e4b5a69788796a5b4c3d2e1f001122334",
                TorrentName = "Severance.S02.1080p.WEB-DL",
                Status = status,
                CategoryId = seriesId,
                Reason = new LocalizedText(TextCodes.RuleMatched, ("rule", "TV episode by season number")),
                Error = null,
                Action = FileAction.Hardlink,
                DestinationRoot = "VIDEO/Series",
                CoversAllFiles = false,
                UpdatedAt = updatedAt ?? UpdatedAt,
                Files = [
                    new PlacementFile {
                        Id = Guid.NewGuid(),
                        Order = 1,
                        Source = "VIDEO/Downloads/Severance.S02.1080p.WEB-DL/Severance.S02E04.1080p.WEB-DL.mkv",
                        Destination = "VIDEO/Series/Severance/Season 02/Severance.S02E04.1080p.WEB-DL.mkv",
                        Action = FileAction.Hardlink,
                        Length = 2_400_000_000,
                        State = PlacementFileState.Pending
                    },
                    new PlacementFile {
                        Id = Guid.NewGuid(),
                        Order = 0,
                        Source = "VIDEO/Downloads/Severance.S02.1080p.WEB-DL/Severance.S02E03.1080p.WEB-DL.mkv",
                        Destination = "VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL.mkv",
                        Action = FileAction.Hardlink,
                        Length = 2_100_000_000,
                        State = PlacementFileState.Pending
                    }
                ],
                SkippedFiles = [new SkippedFile("Severance.S02.1080p.WEB-DL/Sample/sample.mkv", SkipReason.Extra, null)]
            };
            placements.Items.Add(placement);
            return placement;
        }

        [Test]
        public async Task GetListAsync_Placement_MapsSummaryFields_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.Approval);
            AddPlacement(PlacementStatus.Planned);
            queue.Enqueue(new PlacementCommand(PlacementId, PlacementCommandKind.Ignore, null));

            IReadOnlyList<PlacementSummaryDto> list = await facade.GetListAsync(CancellationToken.None);

            PlacementSummaryDto summary = list.Single();
            Assert.That(
                summary with { AvailableActions = [] },
                Is.EqualTo(new PlacementSummaryDto(
                    PlacementId,
                    "Severance.S02.1080p.WEB-DL",
                    PlacementStatus.Planned,
                    seriesId,
                    "TV Shows",
                    new LocalizedText(TextCodes.RuleMatched, ("rule", "TV episode by season number")),
                    null,
                    "VIDEO/Series",
                    2,
                    4_500_000_000,
                    1,
                    false,
                    PlacementCommandKind.Ignore,
                    [],
                    UpdatedAt)));
            Assert.That(
                summary.AvailableActions,
                Is.EqualTo(new[] {
                    PlacementCommandKind.Approve,
                    PlacementCommandKind.AssignCategory,
                    PlacementCommandKind.Ignore
                }));
        }

        [Test]
        public async Task GetListAsync_SeveralPlacements_OrdersByUpdateTimeDescending_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.Approval);
            Guid olderId = new("7a1c0e52-9d3b-4c6e-8f21-5b4a3c2d1e01");
            AddPlacement(PlacementStatus.Done, olderId, UpdatedAt.AddHours(-3));
            AddPlacement(PlacementStatus.Planned);

            IReadOnlyList<PlacementSummaryDto> list = await facade.GetListAsync(CancellationToken.None);

            Assert.That(list.Select(p => p.Id), Is.EqualTo(new[] { PlacementId, olderId }));
        }

        [Test]
        public async Task GetListAsync_CategoryRemoved_HasNoCategoryName_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.Approval);
            Placement placement = AddPlacement(PlacementStatus.Planned);
            placement.CategoryId = Guid.NewGuid();

            IReadOnlyList<PlacementSummaryDto> list = await facade.GetListAsync(CancellationToken.None);

            Assert.That(list.Single().CategoryName, Is.Null);
        }

        [Test]
        public async Task GetDetailAsync_UnknownId_ReturnsNull_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.Approval);

            Assert.That(await facade.GetDetailAsync(PlacementId, CancellationToken.None), Is.Null);
        }

        [Test]
        public async Task GetDetailAsync_Placement_ReturnsFilesSkippedAndJournal_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.Approval);
            AddPlacement(PlacementStatus.Planned);
            JournalEntry mine = new(Guid.NewGuid(), UpdatedAt, JournalLevel.Info, PlacementId, "Severance.S02.1080p.WEB-DL", new LocalizedText(TextCodes.TorrentFound));
            JournalEntry foreign = new(Guid.NewGuid(), UpdatedAt, JournalLevel.Info, Guid.NewGuid(), "Andor.S01E01.1080p.WEB-DL.mkv", new LocalizedText(TextCodes.TorrentFound));
            await journal.AddAsync(mine, CancellationToken.None);
            await journal.AddAsync(foreign, CancellationToken.None);

            PlacementDetailDto? detail = await facade.GetDetailAsync(PlacementId, CancellationToken.None);

            Assert.That(detail, Is.Not.Null);
            Assert.That(detail!.Id, Is.EqualTo(PlacementId));
            Assert.That(detail.TorrentName, Is.EqualTo("Severance.S02.1080p.WEB-DL"));
            Assert.That(detail.Action, Is.EqualTo(FileAction.Hardlink));
            Assert.That(detail.CoversAllFiles, Is.False);
            Assert.That(
                detail.Files,
                Is.EqualTo(new[] {
                    new PlacementFileDto(
                        "VIDEO/Downloads/Severance.S02.1080p.WEB-DL/Severance.S02E03.1080p.WEB-DL.mkv",
                        "VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL.mkv",
                        FileAction.Hardlink,
                        2_100_000_000,
                        PlacementFileState.Pending),
                    new PlacementFileDto(
                        "VIDEO/Downloads/Severance.S02.1080p.WEB-DL/Severance.S02E04.1080p.WEB-DL.mkv",
                        "VIDEO/Series/Severance/Season 02/Severance.S02E04.1080p.WEB-DL.mkv",
                        FileAction.Hardlink,
                        2_400_000_000,
                        PlacementFileState.Pending)
                }));
            Assert.That(
                detail.SkippedFiles,
                Is.EqualTo(new[] { new SkippedFile("Severance.S02.1080p.WEB-DL/Sample/sample.mkv", SkipReason.Extra, null) }));
            Assert.That(detail.Journal, Is.EqualTo(new[] { mine }));
            Assert.That(detail.QueuedCommand, Is.Null);
            Assert.That(detail.AvailableActions, Is.EqualTo(new[] { PlacementCommandKind.Approve, PlacementCommandKind.AssignCategory, PlacementCommandKind.Ignore }));
        }

        [TestCase(PlacementStatus.Done, false, false, PlacementFileState.Installed, FileAction.Hardlink, CleanupKind.Immediately, null, true)]
        [TestCase(PlacementStatus.Done, false, false, PlacementFileState.Installed, FileAction.Hardlink, CleanupKind.Never, null, false)]
        [TestCase(PlacementStatus.Done, false, true, PlacementFileState.Installed, FileAction.Hardlink, CleanupKind.Immediately, null, false)]
        [TestCase(PlacementStatus.Planned, false, false, PlacementFileState.Installed, FileAction.Hardlink, CleanupKind.Immediately, null, false)]
        [TestCase(PlacementStatus.Done, true, false, PlacementFileState.Installed, FileAction.Hardlink, CleanupKind.Immediately, null, false)]
        [TestCase(PlacementStatus.Done, false, true, PlacementFileState.Skipped, FileAction.Move, CleanupKind.Never, null, true)]
        [TestCase(PlacementStatus.Done, false, false, PlacementFileState.Installed, FileAction.Hardlink, null, CleanupKind.AfterThreshold, true)]
        public async Task GetDetailAsync_CleanupBlocked_DependsOnStatusFilesAndPolicy_Test(
            PlacementStatus status,
            bool sourceRemoved,
            bool coversAllFiles,
            PlacementFileState fileState,
            FileAction action,
            CleanupKind? ownKind,
            CleanupKind? generalKind,
            bool expected) {
            settings = TestSettings.Create(ProcessingMode.Automatic);
            seriesId = TestSettings.Category(settings, "TV Shows").Id;
            settings = TestSettings.WithCategory(
                settings with { DefaultCleanup = new CleanupPolicy(generalKind ?? CleanupKind.Never, null, null) },
                "TV Shows",
                c => c with { Cleanup = ownKind == null ? null : new CleanupPolicy(ownKind.Value, null, null) });
            PlacementFacade facade = new(placements, new InMemorySettingsRepository(settings), journal, queue);
            Placement placement = AddPlacement(status);
            placement.SourceRemoved = sourceRemoved;
            placement.CoversAllFiles = coversAllFiles;
            placement.Action = action;
            placement.Files[0].State = fileState;
            placement.Files[1].State = PlacementFileState.Installed;

            PlacementDetailDto? detail = await facade.GetDetailAsync(PlacementId, CancellationToken.None);

            Assert.That(detail!.CleanupBlocked, Is.EqualTo(expected));
        }

        [Test]
        public void EnqueueCommandAsync_UnavailableCommand_ThrowsValidationErrorOnKind_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.Approval);
            AddPlacement(PlacementStatus.Done);

            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.EnqueueCommandAsync(PlacementId, PlacementCommandKind.Approve, null, CancellationToken.None));

            Assert.That(
                exception!.Errors,
                Is.EqualTo(new[] {
                    new ValidationError("kind", new LocalizedText(TextCodes.ActionUnavailable).With("action", new LocalizedText(TextCodes.CommandApprove)).With("status", new LocalizedText(TextCodes.StatusDone)))
                }));
            Assert.That(queue.FindQueued(PlacementId), Is.Null);
        }

        [Test]
        public void EnqueueCommandAsync_ApproveInDryRun_ThrowsValidationError_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.DryRun);
            AddPlacement(PlacementStatus.Planned);

            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.EnqueueCommandAsync(PlacementId, PlacementCommandKind.Approve, null, CancellationToken.None));

            Assert.That(
                exception!.Errors,
                Is.EqualTo(new[] {
                    new ValidationError("kind", new LocalizedText(TextCodes.ActionUnavailable).With("action", new LocalizedText(TextCodes.CommandApprove)).With("status", new LocalizedText(TextCodes.StatusPlanned)))
                }));
        }

        [Test]
        public void EnqueueCommandAsync_AssignUnknownCategory_ThrowsValidationErrorOnCategory_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.Approval);
            AddPlacement(PlacementStatus.Planned);

            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.EnqueueCommandAsync(PlacementId, PlacementCommandKind.AssignCategory, Guid.NewGuid(), CancellationToken.None));

            Assert.That(exception!.Errors, Is.EqualTo(new[] { new ValidationError("categoryId", new LocalizedText(TextCodes.CategoryNotFound)) }));
        }

        [Test]
        public void EnqueueCommandAsync_AssignWithoutCategory_ThrowsValidationErrorOnCategory_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.Approval);
            AddPlacement(PlacementStatus.Planned);

            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.EnqueueCommandAsync(PlacementId, PlacementCommandKind.AssignCategory, null, CancellationToken.None));

            Assert.That(exception!.Errors, Is.EqualTo(new[] { new ValidationError("categoryId", new LocalizedText(TextCodes.CategoryNotFound)) }));
        }

        [Test]
        public async Task EnqueueCommandAsync_UnknownPlacement_ReturnsFalse_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.Approval);

            bool found = await facade.EnqueueCommandAsync(PlacementId, PlacementCommandKind.Approve, null, CancellationToken.None);

            Assert.That(found, Is.False);
            Assert.That(queue.DequeueAll(), Is.Empty);
        }

        [Test]
        public async Task EnqueueCommandAsync_AvailableCommand_QueuesItAndReturnsTrue_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.Approval);
            AddPlacement(PlacementStatus.Planned);

            bool found = await facade.EnqueueCommandAsync(
                PlacementId,
                PlacementCommandKind.AssignCategory,
                seriesId,
                CancellationToken.None);

            Assert.That(found, Is.True);
            Assert.That(
                queue.DequeueAll(),
                Is.EqualTo(new[] { new PlacementCommand(PlacementId, PlacementCommandKind.AssignCategory, seriesId) }));
        }

        [Test]
        public async Task EnqueueApproveAllAsync_ApprovalMode_QueuesOnlyPlannedPlacements_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.Approval);
            Guid secondId = new("7a1c0e52-9d3b-4c6e-8f21-5b4a3c2d1e02");
            Guid doneId = new("7a1c0e52-9d3b-4c6e-8f21-5b4a3c2d1e03");
            AddPlacement(PlacementStatus.Planned);
            AddPlacement(PlacementStatus.Planned, secondId);
            AddPlacement(PlacementStatus.Done, doneId);

            int count = await facade.EnqueueApproveAllAsync(CancellationToken.None);

            Assert.That(count, Is.EqualTo(2));
            Assert.That(
                queue.DequeueAll(),
                Is.EqualTo(new[] {
                    new PlacementCommand(PlacementId, PlacementCommandKind.Approve, null),
                    new PlacementCommand(secondId, PlacementCommandKind.Approve, null)
                }));
        }

        [Test]
        public async Task EnqueueApproveAllAsync_DryRun_QueuesNothing_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.DryRun);
            AddPlacement(PlacementStatus.Planned);

            int count = await facade.EnqueueApproveAllAsync(CancellationToken.None);

            Assert.That(count, Is.EqualTo(0));
            Assert.That(queue.DequeueAll(), Is.Empty);
        }
    }
}
