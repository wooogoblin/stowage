using Stowage.Core.Facades;
using Stowage.Core.Facades.Models;
using Stowage.Core.Placements;
using Stowage.Core.Processing;
using Stowage.Core.Settings;
using Stowage.Core.Tests.Fakes;
using Stowage.Core.Texts;

namespace Stowage.Core.Tests.Facades {
    [TestFixture]
    public class StatusFacadeTests {
        [Test]
        public async Task GetAsync_PlacementsAndScanState_ReturnsModeConnectionAndCounters_Test() {
            InMemoryPlacementRepository placements = new();
            foreach(PlacementStatus status in new[] {
                PlacementStatus.Planned,
                PlacementStatus.Planned,
                PlacementStatus.Done,
                PlacementStatus.Failed,
                PlacementStatus.Unclassified
            }) {
                placements.Items.Add(new Placement { Id = Guid.NewGuid(), Status = status });
            }

            DateTimeOffset lastScan = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
            ScanState state = new() {
                TransmissionConnected = true,
                TransmissionVersion = "4.0.6",
                LastScanAt = lastScan,
                NextScanAt = lastScan.AddSeconds(60)
            };
            StatusFacade facade = new(
                new InMemorySettingsRepository(TestSettings.Create(ProcessingMode.Approval)),
                placements,
                state);

            StatusDto status1 = await facade.GetAsync(CancellationToken.None);

            Assert.That(status1.Mode, Is.EqualTo(ProcessingMode.Approval));
            Assert.That(status1.Transmission, Is.EqualTo(new TransmissionStatusDto(true, null, "4.0.6")));
            Assert.That(status1.LastScanAt, Is.EqualTo(lastScan));
            Assert.That(status1.NextScanAt, Is.EqualTo(lastScan.AddSeconds(60)));
            Assert.That(
                status1.Counts,
                Is.EqualTo(new Dictionary<PlacementStatus, int> {
                    [PlacementStatus.Unclassified] = 1,
                    [PlacementStatus.Planned] = 2,
                    [PlacementStatus.Applying] = 0,
                    [PlacementStatus.Done] = 1,
                    [PlacementStatus.Failed] = 1,
                    [PlacementStatus.Ignored] = 0,
                    [PlacementStatus.RollingBack] = 0,
                    [PlacementStatus.RolledBack] = 0,
                    [PlacementStatus.CleaningSource] = 0
                }));
        }

        [Test]
        public async Task GetAsync_TransmissionDown_ReturnsErrorAndNoScanTimes_Test() {
            ScanState state = new() { TransmissionConnected = false, TransmissionError = new LocalizedText(TextCodes.TransmissionUnavailable, ("error", "Connection refused")) };
            StatusFacade facade = new(
                new InMemorySettingsRepository(TestSettings.Create(ProcessingMode.DryRun)),
                new InMemoryPlacementRepository(),
                state);

            StatusDto status = await facade.GetAsync(CancellationToken.None);

            Assert.That(status.Mode, Is.EqualTo(ProcessingMode.DryRun));
            Assert.That(status.Transmission, Is.EqualTo(new TransmissionStatusDto(false, new LocalizedText(TextCodes.TransmissionUnavailable, ("error", "Connection refused")), null)));
            Assert.That(status.LastScanAt, Is.Null);
            Assert.That(status.NextScanAt, Is.Null);
            Assert.That(status.Counts.Values, Is.All.EqualTo(0));
            Assert.That(status.Counts.Keys, Is.EquivalentTo(Enum.GetValues<PlacementStatus>()));
        }
    }
}
