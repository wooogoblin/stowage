using Microsoft.Extensions.Logging.Abstractions;
using Stowage.Core.Execution;
using Stowage.Core.Placements;
using Stowage.Core.Settings;
using Stowage.Core.Tests.Fakes;
using Stowage.Core.Texts;

namespace Stowage.Core.Tests.Execution {
    [TestFixture]
    public class PlacementExecutorTests {
        const string Source = "VIDEO/Downloads/Severance.S02E03.1080p.WEB-DL.mkv";
        const string Destination = "VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL.mkv";
        const string SecondSource = "VIDEO/Downloads/Severance.S02E04.1080p.WEB-DL.mkv";
        const string SecondDestination = "VIDEO/Series/Severance/Season 02/Severance.S02E04.1080p.WEB-DL.mkv";
        const long Length = 2 * TorrentBuilder.GiB;

        InMemoryLibraryFileSystem fileSystem = null!;
        InMemoryPlacementRepository repository = null!;
        PlacementExecutor executor = null!;

        [SetUp]
        public void SetUp() {
            fileSystem = new InMemoryLibraryFileSystem();
            repository = new InMemoryPlacementRepository();
            executor = new PlacementExecutor(fileSystem, repository, NullLogger<PlacementExecutor>.Instance);
        }

        Placement CreatePlacement(params PlacementFile[] files) {
            foreach(PlacementFile file in files) {
                fileSystem.AddFile(file.Source, file.Length);
            }

            fileSystem.AddDirectory("VIDEO/Series");
            return new Placement {
                Id = Guid.NewGuid(),
                TorrentName = "Severance.S02E03.1080p.WEB-DL",
                Status = PlacementStatus.Applying,
                DestinationRoot = "VIDEO/Series",
                Files = [.. files]
            };
        }

        static PlacementFile CreateFile(
            int order,
            string source = Source,
            string destination = Destination,
            FileAction action = FileAction.Hardlink) {
            return new PlacementFile {
                Id = Guid.NewGuid(),
                Order = order,
                Source = source,
                Destination = destination,
                Action = action,
                Length = Length,
                State = PlacementFileState.Pending
            };
        }

        static string TempOf(PlacementFile file) {
            return $"{file.Destination[..file.Destination.LastIndexOf('/')]}/.stowage-{file.Id:N}.part";
        }

        (Placement Placement, PlacementFile File, string Temp) Stage() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            fileSystem.FailOn(nameof(ILibraryFileSystem.MoveNoReplace), Destination);
            Assert.ThrowsAsync<PlacementException>(() => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));
            return (placement, file, TempOf(file));
        }

        [Test]
        public async Task ApplyAsync_Hardlink_InstallsFileSharingInodeWithSource_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);

            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);

            FileFingerprint expected = fileSystem.GetFingerprint(Source)!;
            Assert.That(file.State, Is.EqualTo(PlacementFileState.Installed));
            Assert.That(file.SourceFingerprint, Is.EqualTo(expected));
            Assert.That(file.ResultFingerprint, Is.EqualTo(expected));
            Assert.That(fileSystem.Paths, Is.EqualTo(new[] { Source, Destination }));
            Assert.That(fileSystem.InodeOf(Destination), Is.EqualTo(fileSystem.InodeOf(Source)));
            Assert.That(fileSystem.FlushedDirectories, Is.EqualTo(new[] { "VIDEO/Series/Severance/Season 02" }));
        }

        [Test]
        public async Task ApplyAsync_Copy_InstallsIndependentFileWithSourceMtime_Test() {
            PlacementFile file = CreateFile(0, action: FileAction.Copy);
            Placement placement = CreatePlacement(file);

            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);

            Assert.That(file.State, Is.EqualTo(PlacementFileState.Installed));
            Assert.That(fileSystem.GetFingerprint(Destination), Is.EqualTo(fileSystem.GetFingerprint(Source)));
            Assert.That(fileSystem.InodeOf(Destination), Is.Not.EqualTo(fileSystem.InodeOf(Source)));
            Assert.That(fileSystem.Paths, Is.EqualTo(new[] { Source, Destination }));
        }

        [Test]
        public async Task ApplyAsync_OneFile_SavesOnlyThatFileRowTwice_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);

            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);

            Assert.That(
                repository.SavedFiles,
                Is.EqualTo(new[] { (file.Id, PlacementFileState.Staged), (file.Id, PlacementFileState.Installed) }));
            Assert.That(repository.SaveCount, Is.EqualTo(0));
        }

        [Test]
        public async Task ApplyAsync_FilesInReverseListOrder_AppliesByOrder_Test() {
            PlacementFile second = CreateFile(1, SecondSource, SecondDestination);
            PlacementFile first = CreateFile(0);
            Placement placement = CreatePlacement(second, first);

            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);

            Assert.That(
                fileSystem.Calls.Where(c => c.StartsWith("CreateHardLink")).Select(c => c.Split(' ')[1]),
                Is.EqualTo(new[] { Source, SecondSource }));
        }

        [Test]
        public async Task ApplyAsync_TwoFilesInOneDirectory_FlushesDirectoryOnce_Test() {
            Placement placement = CreatePlacement(CreateFile(0), CreateFile(1, SecondSource, SecondDestination));

            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);

            Assert.That(fileSystem.FlushedDirectories, Is.EqualTo(new[] { "VIDEO/Series/Severance/Season 02" }));
        }

        [Test]
        public void ApplyAsync_DestinationBusyWithFailPolicy_ThrowsAndLeavesFileUntouched_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            fileSystem.AddFile(Destination, 1234);

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.DestinationBusy, ("path", Destination))));
            Assert.That(file.State, Is.EqualTo(PlacementFileState.Pending));
            Assert.That(fileSystem.GetFingerprint(Destination)!.Length, Is.EqualTo(1234));
            Assert.That(repository.SavedFiles, Is.Empty);
        }

        [Test]
        public async Task ApplyAsync_DestinationBusyWithSkipPolicy_SkipsFileAndContinues_Test() {
            PlacementFile busy = CreateFile(0);
            PlacementFile free = CreateFile(1, SecondSource, SecondDestination);
            Placement placement = CreatePlacement(busy, free);
            fileSystem.AddFile(Destination, 1234);

            await executor.ApplyAsync(placement, CollisionPolicy.Skip, CancellationToken.None);

            Assert.That(busy.State, Is.EqualTo(PlacementFileState.Skipped));
            Assert.That(free.State, Is.EqualTo(PlacementFileState.Installed));
            Assert.That(fileSystem.GetFingerprint(Destination)!.Length, Is.EqualTo(1234));
            Assert.That(fileSystem.FileExists(SecondDestination), Is.True);
            Assert.That(repository.SavedFiles[0], Is.EqualTo((busy.Id, PlacementFileState.Skipped)));
        }

        [Test]
        public async Task ApplyAsync_DestinationBusyWithSuffixPolicy_UsesFirstFreeNumber_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            fileSystem.AddFile(Destination, 1234);

            await executor.ApplyAsync(placement, CollisionPolicy.AddSuffix, CancellationToken.None);

            Assert.That(file.Destination, Is.EqualTo("VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL (2).mkv"));
            Assert.That(file.State, Is.EqualTo(PlacementFileState.Installed));
            Assert.That(fileSystem.GetFingerprint(Destination)!.Length, Is.EqualTo(1234));
            Assert.That(fileSystem.FileExists(file.Destination), Is.True);
        }

        [Test]
        public async Task ApplyAsync_SuffixTwoAlsoBusy_UsesNumberThree_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            fileSystem.AddFile(Destination, 1234);
            fileSystem.AddFile("VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL (2).mkv", 1234);

            await executor.ApplyAsync(placement, CollisionPolicy.AddSuffix, CancellationToken.None);

            Assert.That(file.Destination, Is.EqualTo("VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL (3).mkv"));
        }

        [Test]
        public async Task ApplyAsync_SuffixForFileWithoutExtension_AppendsNumberAtEnd_Test() {
            PlacementFile file = CreateFile(0, "VIDEO/Downloads/Hades/README", "GAMES/Hades/README");
            Placement placement = CreatePlacement(file);
            fileSystem.AddFile("GAMES/Hades/README", 10);

            await executor.ApplyAsync(placement, CollisionPolicy.AddSuffix, CancellationToken.None);

            Assert.That(file.Destination, Is.EqualTo("GAMES/Hades/README (2)"));
        }

        [Test]
        public async Task ApplyAsync_SuffixAvoidsPathPlannedForAnotherFile_Test() {
            PlacementFile first = CreateFile(0);
            PlacementFile second = CreateFile(
                1,
                SecondSource,
                "VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL (2).mkv");
            Placement placement = CreatePlacement(first, second);
            fileSystem.AddFile(Destination, 1234);

            await executor.ApplyAsync(placement, CollisionPolicy.AddSuffix, CancellationToken.None);

            Assert.That(first.Destination, Is.EqualTo("VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.WEB-DL (3).mkv"));
        }

        [Test]
        public void ApplyAsync_SourceMissing_Throws_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            fileSystem.DeleteFile(Source);

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.SourceMissing, ("path", Source))));
        }

        [Test]
        public void ApplyAsync_SourceLengthDiffersFromPlan_Throws_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            fileSystem.Modify(Source, Length - 1, new DateTime(2026, 11, 21, 0, 0, 0, DateTimeKind.Utc));

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.SourceMissing, ("path", Source))));
            Assert.That(fileSystem.Calls.Any(c => c.StartsWith("CreateHardLink")), Is.False);
        }

        [TestCase(FileAction.Hardlink, "CreateHardLink")]
        [TestCase(FileAction.Copy, "CopyAsync")]
        public void ApplyAsync_SourceChangesWhileLinking_DeletesStagedFileAndThrows_Test(FileAction action, string operation) {
            PlacementFile file = CreateFile(0, action: action);
            Placement placement = CreatePlacement(file);
            fileSystem.AfterOperation(
                operation,
                () => fileSystem.Modify(Source, Length + 4096, new DateTime(2026, 11, 22, 8, 0, 0, DateTimeKind.Utc)));

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.SourceChangedDuringApply, ("path", Source))));
            Assert.That(fileSystem.Paths, Is.EqualTo(new[] { Source }));
            Assert.That(file.State, Is.EqualTo(PlacementFileState.Pending));
            Assert.That(repository.SavedFiles, Is.Empty);
        }

        [Test]
        public void ApplyAsync_StaleTemporaryFileFromEarlierCrash_IsReplaced_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            fileSystem.AddFile(TempOf(file), 77);

            Assert.DoesNotThrowAsync(() => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(fileSystem.Paths, Is.EqualTo(new[] { Source, Destination }));
            Assert.That(file.State, Is.EqualTo(PlacementFileState.Installed));
        }

        [Test]
        public void ApplyAsync_CancelledToken_ThrowsBeforeTouchingFiles_Test() {
            Placement placement = CreatePlacement(CreateFile(0));
            using CancellationTokenSource cancellation = new();
            cancellation.Cancel();

            Assert.ThrowsAsync<OperationCanceledException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, cancellation.Token));

            Assert.That(fileSystem.Paths, Is.EqualTo(new[] { Source }));
        }

        [Test]
        public void ApplyAsync_FailureAfterStaging_LeavesFileStagedWithFingerprints_Test() {
            (Placement placement, PlacementFile file, string temp) = Stage();

            Assert.That(file.State, Is.EqualTo(PlacementFileState.Staged));
            Assert.That(file.ResultFingerprint, Is.EqualTo(fileSystem.GetFingerprint(Source)));
            Assert.That(fileSystem.Paths, Is.EqualTo(new[] { Source, temp }));
            Assert.That(repository.SavedFiles, Is.EqualTo(new[] { (file.Id, PlacementFileState.Staged) }));
            Assert.That(placement.Files, Is.EqualTo(new[] { file }));
        }

        [Test]
        public async Task ApplyAsync_StagedWithTemporaryFileAndFreeDestination_PublishesIt_Test() {
            (Placement placement, PlacementFile file, _) = Stage();

            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);

            Assert.That(file.State, Is.EqualTo(PlacementFileState.Installed));
            Assert.That(fileSystem.Paths, Is.EqualTo(new[] { Source, Destination }));
            Assert.That(fileSystem.Calls.Count(c => c.StartsWith("CreateHardLink")), Is.EqualTo(1));
            Assert.That(fileSystem.FlushedDirectories, Is.EqualTo(new[] { "VIDEO/Series/Severance/Season 02" }));
        }

        [Test]
        public async Task ApplyAsync_StagedAndAlreadyPublished_RemovesTemporaryFile_Test() {
            (Placement placement, PlacementFile file, string temp) = Stage();
            fileSystem.CreateHardLink(temp, Destination);

            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);

            Assert.That(file.State, Is.EqualTo(PlacementFileState.Installed));
            Assert.That(fileSystem.Paths, Is.EqualTo(new[] { Source, Destination }));
        }

        [Test]
        public void ApplyAsync_StagedAndDestinationHoldsOtherFile_Throws_Test() {
            (Placement placement, PlacementFile file, string temp) = Stage();
            fileSystem.AddFile(Destination, 5);

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.DestinationBusy, ("path", Destination))));
            Assert.That(file.State, Is.EqualTo(PlacementFileState.Staged));
            Assert.That(fileSystem.FileExists(temp), Is.True);
        }

        [Test]
        public async Task ApplyAsync_StagedTemporaryMissingButDestinationMatches_MarksInstalled_Test() {
            (Placement placement, PlacementFile file, string temp) = Stage();
            fileSystem.MoveNoReplace(temp, Destination);

            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);

            Assert.That(file.State, Is.EqualTo(PlacementFileState.Installed));
            Assert.That(fileSystem.Paths, Is.EqualTo(new[] { Source, Destination }));
            Assert.That(repository.SavedFiles.Last(), Is.EqualTo((file.Id, PlacementFileState.Installed)));
        }

        [Test]
        public void ApplyAsync_StagedTemporaryAndDestinationBothMissing_Throws_Test() {
            (Placement placement, PlacementFile file, string temp) = Stage();
            fileSystem.DeleteFile(temp);

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.StagedLost, ("path", Destination))));
            Assert.That(file.State, Is.EqualTo(PlacementFileState.Staged));
        }

        [Test]
        public void ApplyAsync_StagedTemporaryMissingAndDestinationChanged_Throws_Test() {
            (Placement placement, PlacementFile file, string temp) = Stage();
            fileSystem.DeleteFile(temp);
            fileSystem.AddFile(Destination, 5);

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.StagedLost, ("path", Destination))));
        }

        [Test]
        public async Task ApplyAsync_InstalledFileIntact_DoesNothingMore_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);
            int calls = fileSystem.Calls.Count(c => c.StartsWith("CreateHardLink"));

            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);

            Assert.That(fileSystem.Calls.Count(c => c.StartsWith("CreateHardLink")), Is.EqualTo(calls));
            Assert.That(repository.SavedFiles.Count, Is.EqualTo(2));
        }

        [Test]
        public async Task ApplyAsync_InstalledFileModified_Throws_Test() {
            PlacementFile file = CreateFile(0, action: FileAction.Copy);
            Placement placement = CreatePlacement(file);
            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);
            fileSystem.Modify(Destination, Length + 1, new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc));

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.InstalledChanged, ("path", Destination))));
        }

        [Test]
        public async Task ApplyAsync_InstalledFileDeleted_Throws_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);
            fileSystem.DeleteFile(Destination);

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.InstalledChanged, ("path", Destination))));
        }

        [Test]
        public void ApplyAsync_DestinationRootMissing_ThrowsAndCreatesNothing_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            fileSystem.RemoveDirectory("VIDEO/Series");

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.DestinationDirNotFound, ("path", "VIDEO/Series"))));
            Assert.That(fileSystem.Calls, Is.Empty);
            Assert.That(file.State, Is.EqualTo(PlacementFileState.Pending));
            Assert.That(repository.SavedFiles, Is.Empty);
        }

        [Test]
        public async Task ApplyAsync_DestinationRootExistsWithoutSubfolders_CreatesThemAndInstalls_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);

            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);

            Assert.That(fileSystem.Calls, Does.Contain("CreateDirectory VIDEO/Series/Severance/Season 02"));
            Assert.That(fileSystem.Directories, Does.Contain("VIDEO/Series/Severance/Season 02"));
            Assert.That(file.State, Is.EqualTo(PlacementFileState.Installed));
        }

        [Test]
        public void ApplyAsync_StagedAndDestinationRootRemoved_ThrowsAndKeepsState_Test() {
            (Placement placement, PlacementFile file, _) = Stage();
            fileSystem.RemoveDirectory("VIDEO/Series");

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.DestinationDirNotFound, ("path", "VIDEO/Series"))));
            Assert.That(file.State, Is.EqualTo(PlacementFileState.Staged));
        }

        [TestCase(false, "Input/output error")]
        [TestCase(true, "Access to the path is denied")]
        public void ApplyAsync_DestinationRootCheckFails_ThrowsPlacementExceptionWithPath_Test(bool unauthorized, string message) {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            Exception failure = unauthorized ? new UnauthorizedAccessException(message) : new IOException(message);
            fileSystem.FailOn(nameof(ILibraryFileSystem.DirectoryExists), "VIDEO/Series", failure);

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.FileSystemError, ("path", "VIDEO/Series"), ("error", message))));
            Assert.That(file.State, Is.EqualTo(PlacementFileState.Pending));
        }

        [Test]
        public async Task RollbackAsync_InstalledFiles_RemovesOnlyDestinationsAndEmptyDirectories_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);

            await executor.RollbackAsync(placement, CancellationToken.None);

            Assert.That(file.State, Is.EqualTo(PlacementFileState.RolledBack));
            Assert.That(fileSystem.Paths, Is.EqualTo(new[] { Source }));
            Assert.That(fileSystem.Directories, Does.Contain("VIDEO/Series"));
            Assert.That(fileSystem.Directories, Does.Not.Contain("VIDEO/Series/Severance"));
            Assert.That(fileSystem.Directories, Does.Not.Contain("VIDEO/Series/Severance/Season 02"));
            Assert.That(repository.SavedFiles.Last(), Is.EqualTo((file.Id, PlacementFileState.RolledBack)));
        }

        [Test]
        public async Task RollbackAsync_ForeignFileInDirectory_KeepsDirectoryAndForeignFile_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);
            fileSystem.AddFile("VIDEO/Series/Severance/Season 02/poster.jpg", 52_000);

            await executor.RollbackAsync(placement, CancellationToken.None);

            Assert.That(fileSystem.Paths, Is.EqualTo(new[] { Source, "VIDEO/Series/Severance/Season 02/poster.jpg" }));
            Assert.That(fileSystem.Directories, Does.Contain("VIDEO/Series/Severance/Season 02"));
        }

        [Test]
        public async Task RollbackAsync_DestinationAlreadyDeleted_StillMarksRolledBack_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);
            fileSystem.DeleteFile(Destination);

            await executor.RollbackAsync(placement, CancellationToken.None);

            Assert.That(file.State, Is.EqualTo(PlacementFileState.RolledBack));
        }

        [Test]
        public async Task RollbackAsync_ResultModified_ThrowsBeforeDeletingAnything_Test() {
            PlacementFile first = CreateFile(0, action: FileAction.Copy);
            PlacementFile second = CreateFile(1, SecondSource, SecondDestination, FileAction.Copy);
            Placement placement = CreatePlacement(first, second);
            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);
            fileSystem.Modify(Destination, Length + 1, new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc));

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.RollbackAsync(placement, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.RollbackDestinationChanged, ("path", Destination))));
            Assert.That(fileSystem.FileExists(SecondDestination), Is.True);
            Assert.That(second.State, Is.EqualTo(PlacementFileState.Installed));
            Assert.That(first.State, Is.EqualTo(PlacementFileState.Installed));
        }

        [Test]
        public async Task RollbackAsync_ResultModifiedDuringRollback_StopsWithoutDeletingIt_Test() {
            PlacementFile first = CreateFile(0, action: FileAction.Copy);
            PlacementFile second = CreateFile(1, SecondSource, SecondDestination, FileAction.Copy);
            Placement placement = CreatePlacement(first, second);
            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);
            fileSystem.AfterOperation(
                nameof(ILibraryFileSystem.DeleteFile),
                () => fileSystem.Modify(Destination, Length + 1, new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc)));

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.RollbackAsync(placement, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.RollbackDestinationChanged, ("path", Destination))));
            Assert.That(fileSystem.FileExists(Destination), Is.True);
            Assert.That(fileSystem.FileExists(SecondDestination), Is.False);
            Assert.That(second.State, Is.EqualTo(PlacementFileState.RolledBack));
            Assert.That(first.State, Is.EqualTo(PlacementFileState.Installed));
        }

        [Test]
        public async Task RollbackAsync_SourceDeletedDuringRollback_StopsWithoutDeletingItsCopy_Test() {
            PlacementFile first = CreateFile(0, action: FileAction.Copy);
            PlacementFile second = CreateFile(1, SecondSource, SecondDestination, FileAction.Copy);
            Placement placement = CreatePlacement(first, second);
            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);
            fileSystem.AfterOperation(nameof(ILibraryFileSystem.DeleteFile), () => fileSystem.DeleteFile(Source));

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.RollbackAsync(placement, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.RollbackSingleCopy, ("path", Source))));
            Assert.That(fileSystem.FileExists(Destination), Is.True);
            Assert.That(fileSystem.FileExists(SecondDestination), Is.False);
            Assert.That(second.State, Is.EqualTo(PlacementFileState.RolledBack));
            Assert.That(first.State, Is.EqualTo(PlacementFileState.Installed));
        }

        [Test]
        public async Task RollbackAsync_SourceDeleted_RefusesToDestroyOnlyCopy_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);
            fileSystem.DeleteFile(Source);

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.RollbackAsync(placement, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.RollbackSingleCopy, ("path", Source))));
            Assert.That(fileSystem.FileExists(Destination), Is.True);
            Assert.That(file.State, Is.EqualTo(PlacementFileState.Installed));
        }

        [Test]
        public async Task RollbackAsync_SourceChanged_RefusesToRollBack_Test() {
            PlacementFile file = CreateFile(0, action: FileAction.Copy);
            Placement placement = CreatePlacement(file);
            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);
            fileSystem.Modify(Source, Length + 1, new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc));

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.RollbackAsync(placement, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.RollbackSingleCopy, ("path", Source))));
        }

        [Test]
        public async Task RollbackAsync_SourceRemovedFromTransmission_Throws_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);
            placement.SourceRemoved = true;

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.RollbackAsync(placement, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.RollbackSourceRemoved)));
            Assert.That(fileSystem.FileExists(Destination), Is.True);
        }

        [Test]
        public async Task RollbackAsync_StagedFile_RemovesTemporaryFile_Test() {
            (Placement placement, PlacementFile file, string temp) = Stage();

            await executor.RollbackAsync(placement, CancellationToken.None);

            Assert.That(file.State, Is.EqualTo(PlacementFileState.RolledBack));
            Assert.That(fileSystem.Paths, Is.EqualTo(new[] { Source }));
            Assert.That(fileSystem.FileExists(temp), Is.False);
        }

        [Test]
        public async Task RollbackAsync_PendingAndSkippedFiles_AreNotTouched_Test() {
            PlacementFile skipped = CreateFile(0);
            PlacementFile pending = CreateFile(1, SecondSource, SecondDestination);
            Placement placement = CreatePlacement(skipped, pending);
            skipped.State = PlacementFileState.Skipped;

            await executor.RollbackAsync(placement, CancellationToken.None);

            Assert.That(skipped.State, Is.EqualTo(PlacementFileState.Skipped));
            Assert.That(pending.State, Is.EqualTo(PlacementFileState.Pending));
            Assert.That(repository.SavedFiles, Is.Empty);
        }

        [TestCase(false, "No space left on device")]
        [TestCase(true, "Access to the path is denied")]
        public void ApplyAsync_FileSystemFails_ThrowsPlacementExceptionWithPath_Test(bool unauthorized, string message) {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            Exception failure = unauthorized ? new UnauthorizedAccessException(message) : new IOException(message);
            fileSystem.FailOn(nameof(ILibraryFileSystem.CreateDirectory), "VIDEO/Series/Severance/Season 02", failure);

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.FileSystemError, ("path", Destination), ("error", message))));
            Assert.That(file.State, Is.EqualTo(PlacementFileState.Pending));
        }

        [Test]
        public async Task RollbackAsync_FileSystemFails_ThrowsPlacementExceptionWithPath_Test() {
            PlacementFile file = CreateFile(0);
            Placement placement = CreatePlacement(file);
            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);
            fileSystem.FailOn(nameof(ILibraryFileSystem.DeleteFile), Destination, new IOException("Input/output error"));

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.RollbackAsync(placement, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.FileSystemError, ("path", Destination), ("error", "Input/output error"))));
            Assert.That(file.State, Is.EqualTo(PlacementFileState.Installed));
        }
    }
}
