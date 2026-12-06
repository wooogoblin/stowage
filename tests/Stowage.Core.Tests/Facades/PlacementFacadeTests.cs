using Microsoft.Extensions.Logging.Abstractions;
using Stowage.Core.Execution;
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
        InMemoryLibraryFileSystem fileSystem = null!;
        StowageSettings settings = null!;
        Guid seriesId;

        PlacementFacade CreateFacade(ProcessingMode mode) {
            settings = TestSettings.Create(mode);
            seriesId = TestSettings.Category(settings, "TV Shows").Id;
            return new PlacementFacade(
                placements,
                new InMemorySettingsRepository(settings),
                journal,
                queue,
                new PlacementExecutor(fileSystem, placements, NullLogger<PlacementExecutor>.Instance));
        }

        [SetUp]
        public void SetUp() {
            placements = new InMemoryPlacementRepository();
            journal = new InMemoryJournalRepository();
            queue = new PlacementCommandQueue();
            fileSystem = new InMemoryLibraryFileSystem();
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
            Placement placement = AddPlacement(PlacementStatus.Planned);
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
                    UpdatedAt) { PlanVersion = placement.GetPlanVersion() }));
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
            Placement placement = AddPlacement(PlacementStatus.Planned);
            foreach(PlacementFile file in placement.Files) {
                fileSystem.AddFile(file.Source, file.Length);
            }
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

        [Test]
        public async Task GetDetailAsync_MissingRecordedPaths_KeepsDoneAndExplainsUnavailableRollback_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.Approval);
            Placement placement = AddPlacement(PlacementStatus.Done);
            placement.TorrentPresent = false;
            PlacementFile file = placement.Files.Single(f => f.Order == 0);
            file.State = PlacementFileState.Installed;

            PlacementDetailDto detail = (await facade.GetDetailAsync(placement.Id, CancellationToken.None))!;

            Assert.That(detail.Status, Is.EqualTo(PlacementStatus.Done));
            Assert.That(detail.TorrentPresent, Is.False);
            Assert.That(detail.Files[0].SourceMissing, Is.True);
            Assert.That(detail.Files[0].DestinationMissing, Is.True);
            Assert.That(detail.AvailableActions, Does.Not.Contain(PlacementCommandKind.Rollback));
            Assert.That(detail.RollbackError, Is.EqualTo(new LocalizedText(TextCodes.RollbackSingleCopy, ("path", file.Source))));
            Assert.ThrowsAsync<StowageValidationException>(() =>
                facade.EnqueueCommandAsync(placement.Id, PlacementCommandKind.Rollback, null, CancellationToken.None));
            Assert.That(queue.DequeueAll(), Is.Empty);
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

        [TestCase(true)]
        [TestCase(false)]
        public void EnqueueCommandAsync_MissingOrStalePlanVersion_RejectsApproval_Test(bool supplyVersion) {
            PlacementFacade facade = CreateFacade(ProcessingMode.Approval);
            AddPlacement(PlacementStatus.Planned);

            StowageValidationException? error = Assert.ThrowsAsync<StowageValidationException>(() =>
                facade.EnqueueCommandAsync(
                    PlacementId, PlacementCommandKind.Approve, null, CancellationToken.None, supplyVersion ? Guid.NewGuid() : null));

            Assert.That(error!.Errors.Single().Text.Code, Is.EqualTo(TextCodes.PlanChangedApproveAgain));
            Assert.That(queue.DequeueAll(), Is.Empty);
        }

        [Test]
        public async Task EnqueueApproveAllAsync_ApprovalMode_QueuesOnlyPlannedPlacements_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.Approval);
            Guid secondId = new("7a1c0e52-9d3b-4c6e-8f21-5b4a3c2d1e02");
            Guid doneId = new("7a1c0e52-9d3b-4c6e-8f21-5b4a3c2d1e03");
            Placement first = AddPlacement(PlacementStatus.Planned);
            Placement second = AddPlacement(PlacementStatus.Planned, secondId);
            AddPlacement(PlacementStatus.Done, doneId);

            Dictionary<Guid, Guid> versions = new() {
                [first.Id] = first.GetPlanVersion()!.Value,
                [second.Id] = second.GetPlanVersion()!.Value
            };
            int count = await facade.EnqueueApproveAllAsync(versions, CancellationToken.None);

            Assert.That(count, Is.EqualTo(2));
            Assert.That(
                queue.DequeueAll(),
                Is.EqualTo(new[] {
                    new PlacementCommand(PlacementId, PlacementCommandKind.Approve, null, first.GetPlanVersion()),
                    new PlacementCommand(secondId, PlacementCommandKind.Approve, null, second.GetPlanVersion())
                }));
        }

        [Test]
        public async Task EnqueueApproveAllAsync_DryRun_QueuesNothing_Test() {
            PlacementFacade facade = CreateFacade(ProcessingMode.DryRun);
            Placement placement = AddPlacement(PlacementStatus.Planned);

            int count = await facade.EnqueueApproveAllAsync(
                new Dictionary<Guid, Guid> { [placement.Id] = placement.GetPlanVersion()!.Value }, CancellationToken.None);

            Assert.That(count, Is.EqualTo(0));
            Assert.That(queue.DequeueAll(), Is.Empty);
        }
    }
}
