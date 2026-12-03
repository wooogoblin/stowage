using Microsoft.Data.Sqlite;

namespace Stowage.Service.Tests.Support {
    public sealed class TempDirectory : IDisposable {
        public TempDirectory() {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "stowage-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public string Combine(params string[] parts) {
            return System.IO.Path.Combine([Path, .. parts]);
        }

        public void Dispose() {
            SqliteConnection.ClearAllPools();
            if(Directory.Exists(Path)) {
                Directory.Delete(Path, true);
            }
        }
    }
}
