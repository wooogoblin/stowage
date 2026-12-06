using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Stowage.Core.Classification;
using Stowage.Core.Execution;
using Stowage.Core.Placements;
using Stowage.Core.Planning;
using Stowage.Core.Processing;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;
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
        public async Task ProcessAsync_RestartAfterFailedCleanupWithMissingLibraryCopy_KeepsDownloads_Test() {
            Placement placement = CreatePlacement();
            placement.Action = FileAction.Copy;
            foreach(PlacementFile file in placement.Files) {
                file.Action = FileAction.Copy;
            }

            StowageSettings settings = DefaultSettingsBuilder.Build() with {
                Mode = ProcessingMode.Automatic,
                PathMapping = new PathMapping("/downloads", "VIDEO/Downloads"),
                DefaultCleanup = new CleanupPolicy(CleanupKind.Immediately, null, null),
                Categories = []
            };
            TorrentDto torrent = TorrentFromPlacement(placement);
            Mock<ITransmissionClient> transmission = new();
            TorrentSnapshot snapshot = new([torrent], []);
            transmission.Setup(t => t.GetTorrentsAsync(settings.Transmission, CancellationToken.None))
                .ReturnsAsync(snapshot);
            transmission.SetupSequence(t => t.RemoveWithDataAsync(settings.Transmission, torrent.Id, snapshot, CancellationToken.None))
                .ThrowsAsync(new TransmissionException(new LocalizedText(TextCodes.TransmissionHttpStatus, ("status", "503")), null))
                .Returns(Task.CompletedTask);
            await using(StowageDbContext firstRun = database.CreateContext()) {
                PlacementRepository repository = new(firstRun);
                await repository.AddAsync(placement, CancellationToken.None);
                await new PlacementExecutor(fileSystem, repository, NullLogger<PlacementExecutor>.Instance)
                    .ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);
                placement.Status = PlacementStatus.Done;
                await CreateProcessor(firstRun, transmission.Object).ProcessAsync(torrent, placement, snapshot, settings, CancellationToken.None);
                Assert.That(placement.Status, Is.EqualTo(PlacementStatus.CleaningSource));
                Assert.That(placement.Error?.Code, Is.EqualTo(TextCodes.TransmissionHttpStatus));
            }

            File.Delete(FullPath(placement.Files[0].Destination));
            await using StowageDbContext restarted = database.CreateContext();
            Placement loaded = (await new PlacementRepository(restarted).FindAsync(placement.Id, CancellationToken.None))!;

            await CreateProcessor(restarted, transmission.Object).ProcessAsync(torrent, loaded, snapshot, settings, CancellationToken.None);

            Assert.That(loaded.Error?.Code, Is.EqualTo(TextCodes.LibraryFileChanged));
            Assert.That(loaded.Files.All(f => File.Exists(FullPath(f.Source))), Is.True);
            transmission.Verify(t => t.RemoveWithDataAsync(settings.Transmission, torrent.Id, snapshot, CancellationToken.None), Times.Once);
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task ProcessAsync_AnotherTorrentUsesDownloadDirectoryAlias_DefersRemoval_Test(bool nested) {
            Placement placement = CreatePlacement();
            TorrentDto torrent = TorrentFromPlacement(placement);
            try {
                Directory.CreateSymbolicLink(FullPath("VIDEO/Downloads/Alias"), FullPath("VIDEO/Downloads"));
            } catch(Exception ex) when(ex is UnauthorizedAccessException or IOException) {
                Assert.Ignore("No permission to create symbolic links");
            }

            TorrentDto alias = torrent with {
                Id = torrent.Id + 1,
                Hash = "0a1b2c3d4e5f60718293a4b5c6d7e8f901234567",
                DownloadDir = nested ? torrent.DownloadDir : "/downloads/Alias",
                Files = nested ? torrent.Files.Select(f => f with { Path = "Alias/" + f.Path }).ToList() : torrent.Files
            };
            TorrentSnapshot snapshot = new([torrent, alias], []);
            StowageSettings settings = DefaultSettingsBuilder.Build() with {
                Mode = ProcessingMode.Automatic,
                PathMapping = new PathMapping("/downloads", "VIDEO/Downloads"),
                DefaultCleanup = new CleanupPolicy(CleanupKind.Immediately, null, null),
                Categories = []
            };
            Mock<ITransmissionClient> transmission = new();
            transmission.Setup(t => t.GetTorrentsAsync(settings.Transmission, CancellationToken.None)).ReturnsAsync(snapshot);
            await using StowageDbContext context = database.CreateContext();
            PlacementRepository repository = new(context);
            await repository.AddAsync(placement, CancellationToken.None);
            await new PlacementExecutor(fileSystem, repository, NullLogger<PlacementExecutor>.Instance)
                .ApplyAsync(placement, CollisionPolicy.Fail, CancellationToken.None);
            placement.Status = PlacementStatus.Done;

            await CreateProcessor(context, transmission.Object).ProcessAsync(torrent, placement, snapshot, settings, CancellationToken.None);

            Assert.That(placement.Error?.Code, Is.EqualTo(TextCodes.SymbolicLink));
            Assert.That(placement.Files.All(f => File.Exists(FullPath(f.Source))), Is.True);
            transmission.Verify(
                t => t.RemoveWithDataAsync(settings.Transmission, torrent.Id, snapshot, CancellationToken.None), Times.Never);
        }

        static TorrentDto TorrentFromPlacement(Placement placement) {
            const string SourcePrefix = "VIDEO/Downloads/";
            return new TorrentDto(
                placement.TorrentId, placement.TorrentHash, placement.TorrentName, "/downloads",
                TorrentStatus.Seeding, 1, 1, placement.TorrentAddedAt, null, 0, [], [],
                placement.Files.Select(f => new TorrentFileDto(f.Source[SourcePrefix.Length..], f.Length, f.Length, true)).ToList());
        }

        PlacementProcessor CreateProcessor(StowageDbContext context, ITransmissionClient transmission) {
            PlacementRepository repository = new(context);
            return new PlacementProcessor(
                repository,
                new JournalRepository(context),
                new PlacementExecutor(fileSystem, repository, NullLogger<PlacementExecutor>.Instance),
                new PlacementPlanner(new TorrentClassifier(NullLogger<TorrentClassifier>.Instance)),
                transmission,
                new SettingsRepository(context),
                new SettingsWriteLock(),
                fileSystem,
                TimeProvider.System,
                NullLogger<PlacementProcessor>.Instance);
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

            return placement;
        }

        string FullPath(string relative) {
            return Path.Combine(root, relative);
        }
    }
}
