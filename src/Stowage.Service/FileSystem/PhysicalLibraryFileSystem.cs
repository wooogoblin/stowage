using Microsoft.Extensions.Options;
using Stowage.Core.Execution;
using Stowage.Core.Placements;
using Stowage.Core.Planning;
using Stowage.Core.Texts;
using Stowage.Service.Configuration;

namespace Stowage.Service.FileSystem {
    public class PhysicalLibraryFileSystem : ILibraryFileSystem {
        const string ProbePrefix = ".stowage-probe-";

        readonly string root;
        readonly UnixFileMode directoryMode;
        readonly UnixFileMode fileMode;

        public PhysicalLibraryFileSystem(IOptions<StowageOptions> options) {
            root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(options.Value.DataRoot));
            directoryMode = (UnixFileMode)Convert.ToInt32(options.Value.DirectoryMode, 8);
            fileMode = (UnixFileMode)Convert.ToInt32(options.Value.FileMode, 8);
        }

        public FileFingerprint? GetFingerprint(string path) {
            string full = Resolve(path);
            if(Directory.Exists(full)) {
                throw new PlacementException(new LocalizedText(TextCodes.NotRegularFile, ("path", path)));
            }

            FileInfo info = new(full);
            return info.Exists ? new FileFingerprint(info.Length, info.LastWriteTimeUtc) : null;
        }

        public bool FileExists(string path) {
            return File.Exists(Resolve(path));
        }

        public bool DirectoryExists(string path) {
            return Directory.Exists(Resolve(path));
        }

        public void CreateDirectory(string path) {
            string full = Resolve(path);
            List<string> created = [];
            for(string current = full; current != root && !Directory.Exists(current); current = Path.GetDirectoryName(current)!) {
                created.Add(current);
            }

            Directory.CreateDirectory(full);
            if(OperatingSystem.IsLinux()) {
                foreach(string directory in created) {
                    File.SetUnixFileMode(directory, directoryMode);
                }
            }
        }

        public void CreateHardLink(string source, string destination) {
            HardLinkNative.CreateHardLink(Resolve(source), Resolve(destination));
        }

        public async Task CopyAsync(string source, string destination, CancellationToken cancellationToken) {
            string sourceFull = Resolve(source);
            string destinationFull = Resolve(destination);
            await using(FileStream input = new(
                sourceFull,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                81920,
                FileOptions.Asynchronous | FileOptions.SequentialScan)) {
                await using FileStream output = new(
                    destinationFull,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    81920,
                    FileOptions.Asynchronous);
                await input.CopyToAsync(output, cancellationToken);
                output.Flush(true);
            }

            File.SetLastWriteTimeUtc(destinationFull, File.GetLastWriteTimeUtc(sourceFull));
            if(OperatingSystem.IsLinux()) {
                File.SetUnixFileMode(destinationFull, fileMode);
            }
        }

        public void MoveNoReplace(string source, string destination) {
            File.Move(Resolve(source), Resolve(destination), overwrite: false);
        }

        public void DeleteFile(string path) {
            File.Delete(Resolve(path));
        }

        public void DeleteEmptyDirectories(string directory, string stopAt) {
            string current = directory;
            while(current != stopAt && current.StartsWith(stopAt + "/", StringComparison.Ordinal)) {
                string full = Resolve(current);
                if(!Directory.Exists(full)) {
                    break;
                }

                if(Directory.EnumerateFileSystemEntries(full).Any()) {
                    break;
                }

                Directory.Delete(full);
                current = current[..current.LastIndexOf('/')];
            }
        }

        public void FlushDirectory(string directory) {
            HardLinkNative.FlushDirectory(Resolve(directory));
        }

        public LibraryProbeResult Probe(string sourceDirectory, string destinationDirectory) {
            try {
                bool sourceExists = DirectoryExists(sourceDirectory);
                bool destinationExists = DirectoryExists(destinationDirectory);
                if(!sourceExists) {
                    return new LibraryProbeResult(
                        false,
                        destinationExists,
                        false,
                        false,
                        new LocalizedText(TextCodes.DownloadDirNotFound, ("path", sourceDirectory)));
                }

                if(!destinationExists) {
                    return new LibraryProbeResult(
                        true,
                        false,
                        false,
                        false,
                        new LocalizedText(TextCodes.DestinationDirNotFound, ("path", destinationDirectory)));
                }

                return ProbeDestination(sourceDirectory, destinationDirectory);
            } catch(LibraryPathException ex) {
                return new LibraryProbeResult(false, false, false, false, ex.Text);
            }
        }

        LibraryProbeResult ProbeDestination(string sourceDirectory, string destinationDirectory) {
            string destinationFull = Resolve(destinationDirectory);
            string probePath = Path.Combine(destinationFull, ProbePrefix + Guid.NewGuid().ToString("N"));
            try {
                using(new FileStream(probePath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) {
                }
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                return new LibraryProbeResult(
                    true,
                    true,
                    false,
                    false,
                    new LocalizedText(TextCodes.DestinationNotWritable, ("error", ex.Message)));
            }

            try {
                string? sourceFile = Directory
                    .EnumerateFiles(Resolve(sourceDirectory), "*", new EnumerationOptions {
                        RecurseSubdirectories = true,
                        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint
                    })
                    .FirstOrDefault();
                if(sourceFile == null) {
                    return new LibraryProbeResult(true, true, true, false, new LocalizedText(TextCodes.NoFilesForHardlinkCheck));
                }

                string linkPath = probePath + ".link";
                try {
                    HardLinkNative.CreateHardLink(sourceFile, linkPath);
                } catch(PlacementException ex) {
                    return new LibraryProbeResult(true, true, true, false, ex.Text);
                } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                    return new LibraryProbeResult(true, true, true, false, new LocalizedText(TextCodes.HardlinkCheckFailed, ("error", ex.Message)));
                } finally {
                    File.Delete(linkPath);
                }

                return new LibraryProbeResult(true, true, true, true, null);
            } finally {
                File.Delete(probePath);
            }
        }

        string Resolve(string relativePath) {
            LocalizedText? error = LibraryPathValidator.Validate(relativePath);
            if(error != null) {
                throw new LibraryPathException(error);
            }

            string full = Path.GetFullPath(Path.Combine(root, relativePath));
            if(!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)) {
                throw new LibraryPathException(new LocalizedText(TextCodes.OutsideLibrary, ("path", relativePath)));
            }

            string current = root;
            foreach(string segment in relativePath.Split('/')) {
                current = Path.Combine(current, segment);
                if(!TryGetAttributes(current, out FileAttributes attributes)) {
                    break;
                }

                if(attributes.HasFlag(FileAttributes.ReparsePoint)) {
                    throw new LibraryPathException(new LocalizedText(TextCodes.SymbolicLink, ("path", relativePath)));
                }
            }

            return full;
        }

        static bool TryGetAttributes(string path, out FileAttributes attributes) {
            try {
                attributes = File.GetAttributes(path);
                return true;
            } catch(Exception ex) when(ex is FileNotFoundException or DirectoryNotFoundException) {
                attributes = default;
                return false;
            }
        }
    }
}
