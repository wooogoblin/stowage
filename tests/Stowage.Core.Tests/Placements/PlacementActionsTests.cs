using Stowage.Core.Placements;
using Stowage.Core.Settings;

namespace Stowage.Core.Tests.Placements {
    [TestFixture]
    public class PlacementActionsTests {
        static Placement Create(PlacementStatus status, PlacementFileState fileState, bool sourceRemoved) {
            return new Placement {
                Status = status,
                SourceRemoved = sourceRemoved,
                Files = [new PlacementFile { State = fileState }]
            };
        }

        static PlacementCommandKind[] Parse(string kinds) {
            return kinds
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(Enum.Parse<PlacementCommandKind>)
                .ToArray();
        }

        [TestCase(PlacementStatus.Unclassified, ProcessingMode.DryRun, false, false, "AssignCategory,Ignore")]
        [TestCase(PlacementStatus.Unclassified, ProcessingMode.Approval, false, false, "AssignCategory,Ignore")]
        [TestCase(PlacementStatus.Unclassified, ProcessingMode.Automatic, false, false, "AssignCategory,Ignore")]
        [TestCase(PlacementStatus.Unclassified, ProcessingMode.Automatic, true, false, "")]
        [TestCase(PlacementStatus.Planned, ProcessingMode.DryRun, false, false, "AssignCategory,Ignore")]
        [TestCase(PlacementStatus.Planned, ProcessingMode.Approval, false, false, "Approve,AssignCategory,Ignore")]
        [TestCase(PlacementStatus.Planned, ProcessingMode.Automatic, false, false, "Approve,AssignCategory,Ignore")]
        [TestCase(PlacementStatus.Planned, ProcessingMode.DryRun, true, false, "")]
        [TestCase(PlacementStatus.Planned, ProcessingMode.Approval, true, false, "Approve")]
        [TestCase(PlacementStatus.Applying, ProcessingMode.DryRun, false, false, "")]
        [TestCase(PlacementStatus.Applying, ProcessingMode.Automatic, false, false, "")]
        [TestCase(PlacementStatus.Applying, ProcessingMode.Automatic, true, false, "")]
        [TestCase(PlacementStatus.Done, ProcessingMode.DryRun, false, false, "")]
        [TestCase(PlacementStatus.Done, ProcessingMode.Automatic, false, false, "")]
        [TestCase(PlacementStatus.Done, ProcessingMode.DryRun, true, false, "")]
        [TestCase(PlacementStatus.Done, ProcessingMode.Approval, true, false, "Rollback")]
        [TestCase(PlacementStatus.Done, ProcessingMode.Automatic, true, false, "Rollback")]
        [TestCase(PlacementStatus.Done, ProcessingMode.Automatic, true, true, "Rollback")]
        [TestCase(PlacementStatus.Failed, ProcessingMode.DryRun, false, false, "AssignCategory,Retry,Ignore")]
        [TestCase(PlacementStatus.Failed, ProcessingMode.Automatic, false, false, "AssignCategory,Retry,Ignore")]
        [TestCase(PlacementStatus.Failed, ProcessingMode.DryRun, true, false, "")]
        [TestCase(PlacementStatus.Failed, ProcessingMode.Approval, true, false, "Retry,Rollback")]
        [TestCase(PlacementStatus.Failed, ProcessingMode.Automatic, true, false, "Retry,Rollback")]
        [TestCase(PlacementStatus.Failed, ProcessingMode.Automatic, true, true, "Retry,Rollback")]
        [TestCase(PlacementStatus.Ignored, ProcessingMode.DryRun, false, false, "AssignCategory,Retry")]
        [TestCase(PlacementStatus.Ignored, ProcessingMode.Automatic, false, false, "AssignCategory,Retry")]
        [TestCase(PlacementStatus.Ignored, ProcessingMode.DryRun, true, false, "")]
        [TestCase(PlacementStatus.Ignored, ProcessingMode.Automatic, true, false, "Retry")]
        [TestCase(PlacementStatus.RollingBack, ProcessingMode.DryRun, false, false, "")]
        [TestCase(PlacementStatus.RollingBack, ProcessingMode.Automatic, true, false, "")]
        [TestCase(PlacementStatus.RolledBack, ProcessingMode.DryRun, false, false, "AssignCategory,Retry,Ignore")]
        [TestCase(PlacementStatus.RolledBack, ProcessingMode.Automatic, false, false, "AssignCategory,Retry,Ignore")]
        [TestCase(PlacementStatus.RolledBack, ProcessingMode.DryRun, true, false, "")]
        [TestCase(PlacementStatus.RolledBack, ProcessingMode.Automatic, true, false, "Retry")]
        [TestCase(PlacementStatus.CleaningSource, ProcessingMode.DryRun, false, false, "")]
        [TestCase(PlacementStatus.CleaningSource, ProcessingMode.Automatic, true, false, "")]
        public void GetAvailable_ByStatusModeAndFiles_ReturnsExpectedCommands_Test(
            PlacementStatus status,
            ProcessingMode mode,
            bool hasActiveFiles,
            bool sourceRemoved,
            string expected) {
            Placement placement = Create(
                status,
                hasActiveFiles ? PlacementFileState.Installed : PlacementFileState.Pending,
                sourceRemoved);

            Assert.That(PlacementActions.GetAvailable(placement, mode), Is.EquivalentTo(Parse(expected)));
        }

        [Test]
        public void GetAvailable_StagedFile_CountsAsActive_Test() {
            Placement placement = Create(PlacementStatus.Failed, PlacementFileState.Staged, false);

            Assert.That(
                PlacementActions.GetAvailable(placement, ProcessingMode.Automatic),
                Is.EquivalentTo(Parse("Retry,Rollback")));
        }

        [TestCase(PlacementFileState.Skipped)]
        [TestCase(PlacementFileState.RolledBack)]
        [TestCase(PlacementFileState.Pending)]
        public void GetAvailable_FilesNotOnDisk_DoNotCountAsActive_Test(PlacementFileState state) {
            Placement placement = Create(PlacementStatus.Failed, state, false);

            Assert.That(
                PlacementActions.GetAvailable(placement, ProcessingMode.Automatic),
                Is.EquivalentTo(Parse("AssignCategory,Retry,Ignore")));
        }

        [Test]
        public void GetAvailable_NoFiles_CountsAsNotActive_Test() {
            Placement placement = new() { Status = PlacementStatus.Planned };

            Assert.That(
                PlacementActions.GetAvailable(placement, ProcessingMode.Approval),
                Is.EquivalentTo(Parse("Approve,AssignCategory,Ignore")));
        }
    }
}
