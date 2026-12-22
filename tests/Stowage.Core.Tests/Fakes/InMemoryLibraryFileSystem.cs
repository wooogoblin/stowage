using Stowage.Core.Execution;
using Stowage.Core.Placements;

namespace Stowage.Core.Tests.Fakes {
    public class InMemoryLibraryFileSystem : ILibraryFileSystem {
        record FileEntry(long Length, DateTime LastWriteUtc, int InodeId);

        readonly Dictionary<string, FileEntry> files = [];
        readonly HashSet<string> directories = [];
        readonly List<(string Operation, string Path, Exception Exception)> failures = [];
        readonly List<(string Operation, Action Action)> hooks = [];
        int nextInodeId = 1;

        public List<string> FlushedDirectories { get; } = [];
        public List<string> Calls { get; } = [];
        public List<(string Source, string Destination)> Probes { get; } = [];

        public LibraryProbeResult ProbeResult { get; set; } = new(true, true, true, true, null);

        public IReadOnlyList<string> Paths => files.Keys.OrderBy(p => p, StringComparer.Ordinal).ToList();
        public IReadOnlyCollection<string> Directories => directories;

        public void AddFile(string path, long length, DateTime? lastWriteUtc = null) {
            AddDirectoryChain(DirectoryOf(path));
            files[path] = new FileEntry(length, lastWriteUtc ?? new DateTime(2026, 11, 20, 20, 0, 0, DateTimeKind.Utc), nextInodeId++);
        }

        public void Modify(string path, long length, DateTime lastWriteUtc) {
            FileEntry entry = files[path];
            foreach(string linked in files.Where(f => f.Value.InodeId == entry.InodeId).Select(f => f.Key).ToList()) {
                files[linked] = entry with { Length = length, LastWriteUtc = lastWriteUtc };
            }
        }

        public void AddDirectory(string path) {
            AddDirectoryChain(path);
        }

        public void RemoveDirectory(string path) {
            string prefix = path + "/";
            directories.RemoveWhere(d => d == path || d.StartsWith(prefix, StringComparison.Ordinal));
            foreach(string file in files.Keys.Where(f => f.StartsWith(prefix, StringComparison.Ordinal)).ToList()) {
                files.Remove(file);
            }
        }

        public int InodeOf(string path) {
            return files[path].InodeId;
        }

        public void FailOn(string operation, string path, Exception? exception = null) {
            failures.Add((operation, path, exception ?? new IOException($"{operation} failed: {path}")));
        }

        public void AfterOperation(string operation, Action action) {
            hooks.Add((operation, action));
        }

        public FileFingerprint? GetFingerprint(string path) {
            return files.TryGetValue(path, out FileEntry? entry) ? new FileFingerprint(entry.Length, entry.LastWriteUtc) : null;
        }

        public bool FileExists(string path) {
            return files.ContainsKey(path);
        }

        public bool DirectoryExists(string path) {
            Fail(nameof(DirectoryExists), path);
            return directories.Contains(path);
        }

        public void CreateDirectory(string path) {
            Calls.Add($"CreateDirectory {path}");
            Fail(nameof(CreateDirectory), path);
            AddDirectoryChain(path);
        }

        public void CreateHardLink(string source, string destination) {
            Calls.Add($"CreateHardLink {source} -> {destination}");
            Fail(nameof(CreateHardLink), source, destination);
            FileEntry entry = GetExisting(source);
            RequireDirectory(destination);
            if(files.ContainsKey(destination)) {
                throw new IOException($"File already exists: {destination}");
            }

            files[destination] = entry;
            RunHooks(nameof(CreateHardLink));
        }

        public Task CopyAsync(string source, string destination, CancellationToken cancellationToken) {
            Calls.Add($"CopyAsync {source} -> {destination}");
            Fail(nameof(CopyAsync), source, destination);
            FileEntry entry = GetExisting(source);
            RequireDirectory(destination);
            if(files.ContainsKey(destination)) {
                throw new IOException($"File already exists: {destination}");
            }

            files[destination] = entry with { InodeId = nextInodeId++ };
            RunHooks(nameof(CopyAsync));
            return Task.CompletedTask;
        }

        public void MoveNoReplace(string source, string destination) {
            Calls.Add($"MoveNoReplace {source} -> {destination}");
            Fail(nameof(MoveNoReplace), source, destination);
            FileEntry entry = GetExisting(source);
            RequireDirectory(destination);
            if(files.ContainsKey(destination)) {
                throw new IOException($"File already exists: {destination}");
            }

            files.Remove(source);
            files[destination] = entry;
            RunHooks(nameof(MoveNoReplace));
        }

        public void DeleteFile(string path) {
            Calls.Add($"DeleteFile {path}");
            Fail(nameof(DeleteFile), path);
            files.Remove(path);
            RunHooks(nameof(DeleteFile));
        }

        public void DeleteEmptyDirectories(string directory, string stopAt) {
            Calls.Add($"DeleteEmptyDirectories {directory} {stopAt}");
            string current = directory;
            while(current != stopAt && current.StartsWith(stopAt + "/", StringComparison.Ordinal) && IsEmpty(current)) {
                directories.Remove(current);
                current = DirectoryOf(current);
            }
        }

        public void FlushDirectory(string directory) {
            Calls.Add($"FlushDirectory {directory}");
            FlushedDirectories.Add(directory);
        }

        public LibraryProbeResult Probe(string sourceDirectory, string destinationDirectory) {
            Probes.Add((sourceDirectory, destinationDirectory));
            return ProbeResult;
        }

        void AddDirectoryChain(string path) {
            for(string current = path; current.Length > 0; current = DirectoryOf(current)) {
                directories.Add(current);
            }
        }

        void Fail(string operation, params string[] paths) {
            int index = failures.FindIndex(f => f.Operation == operation && paths.Contains(f.Path));
            if(index >= 0) {
                Exception exception = failures[index].Exception;
                failures.RemoveAt(index);
                throw exception;
            }
        }

        void RunHooks(string operation) {
            foreach((string Operation, Action Action) hook in hooks.Where(h => h.Operation == operation).ToList()) {
                hooks.Remove(hook);
                hook.Action();
            }
        }

        FileEntry GetExisting(string path) {
            return files.TryGetValue(path, out FileEntry? entry)
                ? entry
                : throw new FileNotFoundException($"File not found: {path}");
        }

        void RequireDirectory(string path) {
            if(!directories.Contains(DirectoryOf(path))) {
                throw new DirectoryNotFoundException($"Directory not found: {DirectoryOf(path)}");
            }
        }

        bool IsEmpty(string directory) {
            string prefix = directory + "/";
            return !files.Keys.Any(p => p.StartsWith(prefix, StringComparison.Ordinal))
                && !directories.Any(d => d.StartsWith(prefix, StringComparison.Ordinal));
        }

        static string DirectoryOf(string path) {
            int index = path.LastIndexOf('/');
            return index < 0 ? "" : path[..index];
        }
    }
}
