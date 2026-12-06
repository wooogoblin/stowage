using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Moq;
using Stowage.Core.Classification;
using Stowage.Core.Execution;
using Stowage.Core.Placements;
using Stowage.Core.Planning;
using Stowage.Core.Processing;
using Stowage.Core.Settings;
using Stowage.Core.Torrents;

namespace Stowage.Core.Tests.Fakes {
    public class ProcessingHarness {
        public ProcessingHarness(ProcessingMode mode) : this(TestSettings.Create(mode)) {
        }

        public ProcessingHarness(StowageSettings settings) {
            SettingsRepository = new InMemorySettingsRepository(settings);
            SettingsWriteLock settingsWriteLock = new();
            Transmission
                .Setup(t => t.GetTorrentsAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new TorrentSnapshot(Torrents.ToList(), UnreadableIds.ToList()));
            Transmission
                .Setup(t => t.GetTorrentAsync(It.IsAny<TransmissionConnection>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync((TransmissionConnection _, string hash, CancellationToken _) =>
                    new TorrentSnapshot(Torrents.Where(torrent => torrent.Hash == hash).ToList(), []));
            Transmission
                .Setup(t => t.GetVersionAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync("4.0.6");
            Executor = new PlacementExecutor(FileSystem, Placements, NullLogger<PlacementExecutor>.Instance);
            PlacementProcessor = new PlacementProcessor(
                Placements,
                Journal,
                Executor,
                new PlacementPlanner(new TorrentClassifier(NullLogger<TorrentClassifier>.Instance)),
                Transmission.Object,
                SettingsRepository,
                settingsWriteLock,
                FileSystem,
                Time,
                NullLogger<PlacementProcessor>.Instance);
            CommandProcessor = new PlacementCommandProcessor(
                Placements,
                Journal,
                PlacementProcessor,
                Queue,
                SettingsRepository,
                settingsWriteLock,
                Transmission.Object,
                Time,
                NullLogger<PlacementCommandProcessor>.Instance);
            ScanProcessor = new ScanProcessor(
                Transmission.Object,
                SettingsRepository,
                Placements,
                Journal,
                PlacementProcessor,
                CommandProcessor,
                Queue,
                State,
                Time,
                NullLogger<ScanProcessor>.Instance);
        }

        public InMemoryLibraryFileSystem FileSystem { get; } = new();
        public InMemoryPlacementRepository Placements { get; } = new();
        public InMemoryJournalRepository Journal { get; } = new();
        public InMemorySettingsRepository SettingsRepository { get; }
        public Mock<ITransmissionClient> Transmission { get; } = new();
        public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        public PlacementCommandQueue Queue { get; } = new();
        public ScanState State { get; } = new();
        public PlacementExecutor Executor { get; }
        public PlacementProcessor PlacementProcessor { get; }
        public PlacementCommandProcessor CommandProcessor { get; }
        public ScanProcessor ScanProcessor { get; }
        public List<TorrentDto> Torrents { get; } = [];
        public List<int> UnreadableIds { get; } = [];
        public StowageSettings Settings => SettingsRepository.Current;

        public void AddTorrent(TorrentDto torrent) {
            Torrents.Add(torrent);
            SeedSources(torrent);
        }

        public void SeedSources(TorrentDto torrent) {
            string sourceDirectory = PathMapper.ToLibrarySource(Settings.PathMapping, torrent.DownloadDir)!;
            foreach(TorrentFileDto file in torrent.Files) {
                FileSystem.AddFile(sourceDirectory + "/" + file.Path, file.Length);
            }
        }

        public Task ProcessAsync(TorrentDto torrent, Placement? placement, StowageSettings? settings = null) {
            return PlacementProcessor.ProcessAsync(
                torrent,
                placement,
                new TorrentSnapshot(Torrents, UnreadableIds),
                settings ?? Settings,
                CancellationToken.None);
        }

        public async Task<Placement> ProcessNewAsync(TorrentDto torrent, StowageSettings? settings = null) {
            await ProcessAsync(torrent, null, settings);
            return Placements.Items.Single(p => p.TorrentHash == torrent.Hash);
        }

        public async Task RunCommandAsync(Placement placement, PlacementCommandKind kind, Guid? categoryId = null, StowageSettings? settings = null) {
            if(settings != null && settings != Settings) {
                await SettingsRepository.SaveAsync(settings with { Revision = Settings.Revision }, CancellationToken.None);
            }

            await CommandProcessor.ProcessAsync(
                new PlacementCommand(placement.Id, kind, categoryId, placement.GetPlanVersion()),
                new TorrentSnapshot(Torrents, UnreadableIds),
                Settings,
                CancellationToken.None);
        }
    }
}
