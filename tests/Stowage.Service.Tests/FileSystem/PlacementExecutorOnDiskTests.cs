using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Stowage.Core.Execution;
using Stowage.Core.Placements;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Service.Configuration;
using Stowage.Service.FileSystem;
using Stowage.Service.Storage;
using Stowage.Service.Tests.Support;

namespace Stowage.Service.Tests.FileSystem {
    [TestFixture]
    public class PlacementExecutorOnDiskTests {
        const string Torrent = "Severance.S02E03.1080p.WEB-DL";

        TempDirectory directory = null!;
        TestDatabase database = null!;
        string root = null!;
        PhysicalLibraryFileSystem fileSystem = null!;

        [SetUp]
        public void SetUp() {
            directory = new TempDirectory();
            database = new TestDatabase();
            root = directory.Combine("data");
            Directory.CreateDirectory(root);
            fileSystem = new PhysicalLibraryFileSystem(Options.Create(new StowageOptions { DataRoot = root }));
        }

        [TearDown]
        public void TearDown() {
            database.Dispose();
            directory.Dispose();
        }

        [Test]
        public async Task ApplyAndRollback_TwoFilesOnDisk_HardlinksThenRemovesOnlyTheirOwnFiles_Test() {
            Placement placement = CreatePlacement();
            string firstSource = placement.Files[0].Source;
            string secondSource = placement.Files[1].Source;
            await using StowageDbContext context = database.CreateContext();
            PlacementRepository repository = new(context);
            await repository.AddAsync(placement, CancellationToken.None);
            PlacementExecutor executor = new(fileSystem, repository, NullLogger<PlacementExecutor>.Instance);

            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);

            Assert.That(placement.Files.Select(f => f.State), Is.All.EqualTo(PlacementFileState.Installed));
            File.AppendAllText(FullPath(firstSource), "-tail");
            Assert.That(File.ReadAllText(FullPath(placement.Files[0].Destination)), Is.EqualTo("episode-one-tail"));
            Assert.That(File.ReadAllText(FullPath(placement.Files[1].Destination)), Is.EqualTo("episode-two"));
            Assert.That(Directory.GetFileSystemEntries(FullPath("VIDEO/Series/Severance/Season 02")).Length, Is.EqualTo(2));

            await using StowageDbContext stored = database.CreateContext();
            Placement reloaded = (await new PlacementRepository(stored).FindAsync(placement.Id, CancellationToken.None))!;
            Assert.That(reloaded.Files.Select(f => f.State), Is.All.EqualTo(PlacementFileState.Installed));
            Assert.That(
                reloaded.Files[1].SourceFingerprint,
                Is.EqualTo(fileSystem.GetFingerprint(secondSource)));
            Assert.That(
                reloaded.Files[1].ResultFingerprint,
                Is.EqualTo(fileSystem.GetFingerprint(placement.Files[1].Destination)));

            File.WriteAllText(FullPath(firstSource), "episode-one");
            File.SetLastWriteTimeUtc(FullPath(firstSource), placement.Files[0].SourceFingerprint!.LastWriteUtc);
            await executor.RollbackAsync(placement, CancellationToken.None);

            Assert.That(placement.Files.Select(f => f.State), Is.All.EqualTo(PlacementFileState.RolledBack));
            Assert.That(File.Exists(FullPath(placement.Files[0].Destination)), Is.False);
            Assert.That(File.Exists(FullPath(placement.Files[1].Destination)), Is.False);
            Assert.That(Directory.Exists(FullPath("VIDEO/Series/Severance/Season 02")), Is.False);
            Assert.That(Directory.Exists(FullPath("VIDEO/Series/Severance")), Is.False);
            Assert.That(Directory.Exists(FullPath("VIDEO/Series")), Is.True);
            Assert.That(File.ReadAllText(FullPath(firstSource)), Is.EqualTo("episode-one"));
            Assert.That(File.ReadAllText(FullPath(secondSource)), Is.EqualTo("episode-two"));

            await using StowageDbContext afterRollback = database.CreateContext();
            Placement rolledBack = (await new PlacementRepository(afterRollback).FindAsync(placement.Id, CancellationToken.None))!;
            Assert.That(rolledBack.Files.Select(f => f.State), Is.All.EqualTo(PlacementFileState.RolledBack));
        }

        [Test]
        public async Task ApplyAsync_CopyAction_PreservesSourceAndStoresMatchingFingerprints_Test() {
            Placement placement = CreatePlacement();
            foreach(PlacementFile file in placement.Files) {
                file.Action = FileAction.Copy;
            }

            await using StowageDbContext context = database.CreateContext();
            PlacementRepository repository = new(context);
            await repository.AddAsync(placement, CancellationToken.None);
            PlacementExecutor executor = new(fileSystem, repository, NullLogger<PlacementExecutor>.Instance);

            await executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);

            foreach(PlacementFile file in placement.Files) {
                Assert.That(file.State, Is.EqualTo(PlacementFileState.Installed));
                Assert.That(file.ResultFingerprint, Is.EqualTo(file.SourceFingerprint));
                Assert.That(fileSystem.GetFingerprint(file.Destination), Is.EqualTo(file.SourceFingerprint));
            }

            File.AppendAllText(FullPath(placement.Files[0].Source), "-tail");
            Assert.That(File.ReadAllText(FullPath(placement.Files[0].Destination)), Is.EqualTo("episode-one"));
        }

        [Test]
        public async Task ApplyAsync_DestinationRootMissing_RefusesAndCreatesNoFolder_Test() {
            Placement placement = CreatePlacement();
            Directory.Delete(FullPath("VIDEO/Series"));
            await using StowageDbContext context = database.CreateContext();
            PlacementRepository repository = new(context);
            await repository.AddAsync(placement, CancellationToken.None);
            PlacementExecutor executor = new(fileSystem, repository, NullLogger<PlacementExecutor>.Instance);

            PlacementException? exception = Assert.ThrowsAsync<PlacementException>(
                () => executor.ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None));

            Assert.That(exception!.Text, Is.EqualTo(new LocalizedText(TextCodes.DestinationDirNotFound, ("path", "VIDEO/Series"))));
            Assert.That(Directory.Exists(FullPath("VIDEO/Series")), Is.False);
            Assert.That(placement.Files.Select(f => f.State), Is.All.EqualTo(PlacementFileState.Pending));
        }

        Placement CreatePlacement() {
            Placement placement = PlacementFactory.Create(Torrent, "9f3c1d2e4b5a69788796a5b4c3d2e1f001122334");
            placement.SkippedFiles = [];
            string[] contents = ["episode-one", "episode-two"];
            for(int index = 0; index < placement.Files.Count; index++) {
                PlacementFile file = placement.Files[index];
                file.Source = $"VIDEO/Downloads/{Torrent}/{Torrent}.E{index + 3:00}.mkv";
                file.Destination = $"VIDEO/Series/Severance/Season 02/Severance.S02E{index + 3:00}.mkv";
                file.Length = contents[index].Length;
                string full = FullPath(file.Source);
                Directory.CreateDirectory(Path.GetDirectoryName(full)!);
                File.WriteAllText(full, contents[index]);
                File.SetLastWriteTimeUtc(full, PlacementFactory.FileTime);
            }

            Directory.CreateDirectory(FullPath("VIDEO/Series"));
            return placement;
        }

        string FullPath(string relative) {
            return Path.Combine(root, relative);
        }
    }
}
