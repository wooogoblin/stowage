using Stowage.Service.Tests.Support;
using Stowage.Service.Workers;

namespace Stowage.Service.Tests.Workers {
    [TestFixture]
    public class InstanceLockTests {
        TempDirectory directory = null!;

        [SetUp]
        public void SetUp() {
            directory = new TempDirectory();
        }

        [TearDown]
        public void TearDown() {
            directory.Dispose();
        }

        [Test]
        public void Acquire_SecondInstanceInSameDirectory_ThrowsIoException_Test() {
            using InstanceLock first = InstanceLock.Acquire(directory.Combine("state"));

            Assert.Throws<IOException>(() => InstanceLock.Acquire(directory.Combine("state")));
        }

        [Test]
        public void Acquire_AfterFirstDisposed_Succeeds_Test() {
            InstanceLock.Acquire(directory.Combine("state")).Dispose();

            using InstanceLock second = InstanceLock.Acquire(directory.Combine("state"));

            Assert.That(File.Exists(directory.Combine("state", "instance.lock")), Is.True);
        }
    }
}
