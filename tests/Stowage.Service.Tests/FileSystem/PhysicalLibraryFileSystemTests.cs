using System.Runtime.Versioning;
using Microsoft.Extensions.Options;
using Stowage.Core.Execution;
using Stowage.Core.Placements;
using Stowage.Core.Texts;
using Stowage.Service.Configuration;
using Stowage.Service.FileSystem;
using Stowage.Service.Tests.Support;

namespace Stowage.Service.Tests.FileSystem {
    [TestFixture]
    public class PhysicalLibraryFileSystemTests {
        const string SourceFile = "VIDEO/Downloads/Severance.S02E03.1080p.WEB-DL/Severance.S02E03.1080p.WEB-DL.mkv";
        static readonly DateTime SourceTime = new(2026, 11, 20, 20, 0, 0, 123, DateTimeKind.Utc);

        TempDirectory directory = null!;
        string root = null!;
        PhysicalLibraryFileSystem fileSystem = null!;

        [SetUp]
        public void SetUp() {
            directory = new TempDirectory();
            root = directory.Combine("data");
            Directory.CreateDirectory(root);
            fileSystem = new PhysicalLibraryFileSystem(Options.Create(new StowageOptions {
                DataRoot = root,
                DirectoryMode = "775",
                FileMode = "664"
            }));
        }

        [TearDown]
        public void TearDown() {
            directory.Dispose();
        }

        [Test]
        public void CreateHardLink_SourceAndLink_ShareContentAndFingerprint_Test() {
            WriteFile(SourceFile, "frame-data");
            fileSystem.CreateDirectory("VIDEO/Series/Severance/Season 02");

            fileSystem.CreateHardLink(SourceFile, "VIDEO/Series/Severance/Season 02/E03.mkv");
            File.AppendAllText(FullPath(SourceFile), "-more");

            Assert.That(File.ReadAllText(FullPath("VIDEO/Series/Severance/Season 02/E03.mkv")), Is.EqualTo("frame-data-more"));
            Assert.That(
                fileSystem.GetFingerprint("VIDEO/Series/Severance/Season 02/E03.mkv"),
                Is.EqualTo(fileSystem.GetFingerprint(SourceFile)));
        }

        [Test]
        public void CreateHardLink_DestinationExists_ThrowsIoException_Test() {
            WriteFile(SourceFile, "frame-data");
            WriteFile("VIDEO/Series/E03.mkv", "other");

            IOException? exception = Assert.Throws<IOException>(
                () => fileSystem.CreateHardLink(SourceFile, "VIDEO/Series/E03.mkv"));

            Assert.That(exception!.Message, Does.StartWith("File already exists:"));
            Assert.That(File.ReadAllText(FullPath("VIDEO/Series/E03.mkv")), Is.EqualTo("other"));
        }

        [Test]
        public async Task CopyAsync_CopiesContentAndKeepsLastWriteTime_Test() {
            WriteFile(SourceFile, "frame-data", SourceTime);
            fileSystem.CreateDirectory("VIDEO/Movies");

            await fileSystem.CopyAsync(SourceFile, "VIDEO/Movies/E03.mkv", CancellationToken.None);

            Assert.That(File.ReadAllText(FullPath("VIDEO/Movies/E03.mkv")), Is.EqualTo("frame-data"));
            Assert.That(
                fileSystem.GetFingerprint("VIDEO/Movies/E03.mkv"),
                Is.EqualTo(new FileFingerprint(10, SourceTime)));
            Assert.That(fileSystem.GetFingerprint(SourceFile), Is.EqualTo(new FileFingerprint(10, SourceTime)));
        }

        [Test]
        public void CopyAsync_DestinationExists_ThrowsIoExceptionAndKeepsDestination_Test() {
            WriteFile(SourceFile, "frame-data");
            WriteFile("VIDEO/Movies/E03.mkv", "other");

            Assert.ThrowsAsync<IOException>(
                () => fileSystem.CopyAsync(SourceFile, "VIDEO/Movies/E03.mkv", CancellationToken.None));

            Assert.That(File.ReadAllText(FullPath("VIDEO/Movies/E03.mkv")), Is.EqualTo("other"));
        }

        [Test]
        public void MoveNoReplace_DestinationFree_MovesFile_Test() {
            WriteFile("VIDEO/Series/.stowage-1.part", "frame-data");

            fileSystem.MoveNoReplace("VIDEO/Series/.stowage-1.part", "VIDEO/Series/E03.mkv");

            Assert.That(fileSystem.FileExists("VIDEO/Series/.stowage-1.part"), Is.False);
            Assert.That(File.ReadAllText(FullPath("VIDEO/Series/E03.mkv")), Is.EqualTo("frame-data"));
        }

        [Test]
        public void MoveNoReplace_DestinationExists_ThrowsAndKeepsBothFiles_Test() {
            WriteFile("VIDEO/Series/.stowage-1.part", "new");
            WriteFile("VIDEO/Series/E03.mkv", "old");

            Assert.Throws<IOException>(() => fileSystem.MoveNoReplace("VIDEO/Series/.stowage-1.part", "VIDEO/Series/E03.mkv"));

            Assert.That(File.ReadAllText(FullPath("VIDEO/Series/E03.mkv")), Is.EqualTo("old"));
            Assert.That(File.ReadAllText(FullPath("VIDEO/Series/.stowage-1.part")), Is.EqualTo("new"));
        }

        [Test]
        public void GetFingerprint_MissingFile_ReturnsNull_Test() {
            Assert.That(fileSystem.GetFingerprint("VIDEO/Series/missing.mkv"), Is.Null);
        }

        [Test]
        public void GetFingerprint_Directory_ThrowsPlacementException_Test() {
            Directory.CreateDirectory(FullPath("VIDEO/Series"));

            PlacementException? exception = Assert.Throws<PlacementException>(() => fileSystem.GetFingerprint("VIDEO/Series"));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.NotRegularFile, ("path", "VIDEO/Series"))));
        }

        [Test]
        public void GetFingerprint_ParentSegment_ThrowsLibraryPathException_Test() {
            LibraryPathException? exception = Assert.Throws<LibraryPathException>(
                () => fileSystem.GetFingerprint("VIDEO/../../outside.txt"));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.PathDotSegment, ("path", "VIDEO/../../outside.txt"), ("segment", ".."))));
        }

        [Test]
        public void GetFingerprint_SymlinkInIntermediateSegment_ThrowsLibraryPathException_Test() {
            WriteFile("VIDEO/Real/inner/Severance.S02E03.mkv", "frame-data");
            CreateDirectorySymlink("VIDEO/Downloads/linked", FullPath("VIDEO/Real"));

            LibraryPathException? exception = Assert.Throws<LibraryPathException>(
                () => fileSystem.GetFingerprint("VIDEO/Downloads/linked/inner/Severance.S02E03.mkv"));

            Assert.That(
                exception!.Text,
                Is.EqualTo(new LocalizedText(TextCodes.SymbolicLink, ("path", "VIDEO/Downloads/linked/inner/Severance.S02E03.mkv"))));
        }

        [Test]
        public void GetFingerprint_SymlinkAsLastSegment_ThrowsLibraryPathException_Test() {
            WriteFile("VIDEO/Real/Severance.S02E03.mkv", "frame-data");
            string link = FullPath("VIDEO/Downloads/Severance.S02E03.mkv");
            Directory.CreateDirectory(Path.GetDirectoryName(link)!);
            try {
                File.CreateSymbolicLink(link, FullPath("VIDEO/Real/Severance.S02E03.mkv"));
            } catch(Exception ex) when(ex is UnauthorizedAccessException or IOException) {
                Assert.Ignore("No permission to create symbolic links");
            }

            Assert.Throws<LibraryPathException>(() => fileSystem.GetFingerprint("VIDEO/Downloads/Severance.S02E03.mkv"));
        }

        [Test]
        public void CreateDirectory_NestedPath_CreatesAllLevels_Test() {
            fileSystem.CreateDirectory("VIDEO/Series/Severance/Season 02");

            Assert.That(fileSystem.DirectoryExists("VIDEO/Series/Severance/Season 02"), Is.True);
            Assert.That(fileSystem.DirectoryExists("VIDEO/Series/Severance/Season 03"), Is.False);
        }

        [Test]
        public void DeleteFile_ExistingFile_RemovesIt_Test() {
            WriteFile("VIDEO/Series/E03.mkv", "frame-data");

            fileSystem.DeleteFile("VIDEO/Series/E03.mkv");

            Assert.That(fileSystem.FileExists("VIDEO/Series/E03.mkv"), Is.False);
        }

        [Test]
        public void DeleteEmptyDirectories_EmptyChain_StopsAtStopAt_Test() {
            fileSystem.CreateDirectory("VIDEO/Series/Severance/Season 02");

            fileSystem.DeleteEmptyDirectories("VIDEO/Series/Severance/Season 02", "VIDEO/Series");

            Assert.That(fileSystem.DirectoryExists("VIDEO/Series/Severance"), Is.False);
            Assert.That(fileSystem.DirectoryExists("VIDEO/Series"), Is.True);
        }

        [Test]
        public void DeleteEmptyDirectories_NonEmptyParent_KeepsParent_Test() {
            fileSystem.CreateDirectory("VIDEO/Series/Severance/Season 02");
            WriteFile("VIDEO/Series/Severance/Season 01/E01.mkv", "frame-data");

            fileSystem.DeleteEmptyDirectories("VIDEO/Series/Severance/Season 02", "VIDEO/Series");

            Assert.That(fileSystem.DirectoryExists("VIDEO/Series/Severance/Season 02"), Is.False);
            Assert.That(fileSystem.DirectoryExists("VIDEO/Series/Severance"), Is.True);
        }

        [Test]
        public void FlushDirectory_ExistingDirectory_DoesNotThrow_Test() {
            fileSystem.CreateDirectory("VIDEO/Series");

            Assert.DoesNotThrow(() => fileSystem.FlushDirectory("VIDEO/Series"));
        }

        [Test]
        [Platform("Linux")]
        public void FlushDirectory_MissingDirectory_ThrowsIoException_Test() {
            Assert.Throws<IOException>(() => fileSystem.FlushDirectory("VIDEO/Series"));
        }

        [Test]
        [Platform("Linux")]
        [SupportedOSPlatform("linux")]
        public void CreateDirectory_Linux_AppliesDirectoryModeToEveryCreatedLevel_Test() {
            const UnixFileMode expected = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                | UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute
                | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

            fileSystem.CreateDirectory("VIDEO/Series/Severance");

            Assert.That(File.GetUnixFileMode(FullPath("VIDEO")), Is.EqualTo(expected));
            Assert.That(File.GetUnixFileMode(FullPath("VIDEO/Series")), Is.EqualTo(expected));
            Assert.That(File.GetUnixFileMode(FullPath("VIDEO/Series/Severance")), Is.EqualTo(expected));
        }

        [Test]
        [Platform("Linux")]
        [SupportedOSPlatform("linux")]
        public async Task CopyAsync_Linux_AppliesFileMode_Test() {
            const UnixFileMode expected = UnixFileMode.UserRead | UnixFileMode.UserWrite
                | UnixFileMode.GroupRead | UnixFileMode.GroupWrite
                | UnixFileMode.OtherRead;
            WriteFile(SourceFile, "frame-data");
            fileSystem.CreateDirectory("VIDEO/Movies");

            await fileSystem.CopyAsync(SourceFile, "VIDEO/Movies/E03.mkv", CancellationToken.None);

            Assert.That(File.GetUnixFileMode(FullPath("VIDEO/Movies/E03.mkv")), Is.EqualTo(expected));
        }

        [Test]
        [Platform("Linux")]
        public void CreateHardLink_Linux_NameWithColonAndBackslash_IsAllowed_Test() {
            WriteFile(SourceFile, "frame-data");
            fileSystem.CreateDirectory("VIDEO/Series");

            fileSystem.CreateHardLink(SourceFile, "VIDEO/Series/Severance: S02\\E03.mkv");

            Assert.That(fileSystem.FileExists("VIDEO/Series/Severance: S02\\E03.mkv"), Is.True);
        }

        [Test]
        [Platform("Linux")]
        public void CreateHardLinkNative_Linux_OtherFileSystem_ThrowsCrossDeviceMessage_Test() {
            const string sharedMemory = "/dev/shm";
            if(!Directory.Exists(sharedMemory)) {
                Assert.Ignore("No /dev/shm to check another file system");
            }

            string source = directory.Combine("source.bin");
            File.WriteAllText(source, "frame-data");
            string destination = Path.Combine(sharedMemory, "stowage-tests-" + Guid.NewGuid().ToString("N"));
            try {
                PlacementException? exception = null;
                try {
                    HardLinkNative.CreateHardLink(source, destination);
                } catch(PlacementException ex) {
                    exception = ex;
                }

                if(exception == null) {
                    Assert.Ignore("Temp folder and /dev/shm are on the same file system");
                }

                Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.CrossDevice)));
            } finally {
                File.Delete(destination);
            }
        }

        [Test]
        public void Probe_SameFileSystem_ReportsEverythingWorkingAndLeavesNoTraces_Test() {
            WriteFile(SourceFile, "frame-data");
            Directory.CreateDirectory(FullPath("VIDEO/Series"));

            LibraryProbeResult result = fileSystem.Probe("VIDEO/Downloads", "VIDEO/Series");

            Assert.That(result, Is.EqualTo(new LibraryProbeResult(true, true, true, true, null)));
            Assert.That(Directory.GetFileSystemEntries(FullPath("VIDEO/Series")), Is.Empty);
            Assert.That(File.ReadAllText(FullPath(SourceFile)), Is.EqualTo("frame-data"));
            Assert.That(Directory.GetFiles(FullPath("VIDEO/Downloads"), "*", SearchOption.AllDirectories).Length, Is.EqualTo(1));
        }

        [Test]
        public void Probe_DestinationMissing_ReportsMissingDestination_Test() {
            WriteFile(SourceFile, "frame-data");

            LibraryProbeResult result = fileSystem.Probe("VIDEO/Downloads", "VIDEO/Series");

            Assert.That(result, Is.EqualTo(new LibraryProbeResult(true, false, false, false, new LocalizedText(TextCodes.DestinationDirNotFound, ("path", "VIDEO/Series")))));
        }

        [Test]
        public void Probe_SourceMissing_ReportsMissingSource_Test() {
            Directory.CreateDirectory(FullPath("VIDEO/Series"));

            LibraryProbeResult result = fileSystem.Probe("VIDEO/Downloads", "VIDEO/Series");

            Assert.That(result, Is.EqualTo(new LibraryProbeResult(false, true, false, false, new LocalizedText(TextCodes.DownloadDirNotFound, ("path", "VIDEO/Downloads")))));
        }

        [Test]
        public void Probe_EmptySource_CannotCheckHardlink_Test() {
            Directory.CreateDirectory(FullPath("VIDEO/Downloads"));
            Directory.CreateDirectory(FullPath("VIDEO/Series"));

            LibraryProbeResult result = fileSystem.Probe("VIDEO/Downloads", "VIDEO/Series");

            Assert.That(
                result,
                Is.EqualTo(new LibraryProbeResult(true, true, true, false, new LocalizedText(TextCodes.NoFilesForHardlinkCheck))));
        }

        string FullPath(string relative) {
            return Path.Combine(root, relative);
        }

        void WriteFile(string relative, string content, DateTime? lastWriteUtc = null) {
            string full = FullPath(relative);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            File.WriteAllText(full, content);
            if(lastWriteUtc != null) {
                File.SetLastWriteTimeUtc(full, lastWriteUtc.Value);
            }
        }

        void CreateDirectorySymlink(string relativeLink, string target) {
            string link = FullPath(relativeLink);
            Directory.CreateDirectory(Path.GetDirectoryName(link)!);
            try {
                Directory.CreateSymbolicLink(link, target);
            } catch(Exception ex) when(ex is UnauthorizedAccessException or IOException) {
                Assert.Ignore("No permission to create symbolic links");
            }
        }
    }
}
