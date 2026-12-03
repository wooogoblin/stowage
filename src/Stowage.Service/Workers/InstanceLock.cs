namespace Stowage.Service.Workers {
    public sealed class InstanceLock(FileStream stream) : IDisposable {
        const string FileName = "instance.lock";

        public static InstanceLock Acquire(string stateDirectory) {
            Directory.CreateDirectory(stateDirectory);
            string path = Path.Combine(stateDirectory, FileName);
            return new InstanceLock(new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None));
        }

        public void Dispose() {
            stream.Dispose();
        }
    }
}
