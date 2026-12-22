using Microsoft.Extensions.Logging;
using Stowage.Core.Placements;
using Stowage.Core.Settings;
using Stowage.Core.Texts;

namespace Stowage.Core.Execution {
    public class PlacementExecutor(
        ILibraryFileSystem fileSystem,
        IPlacementRepository repository,
        ILogger<PlacementExecutor> logger) {
        public async Task ApplyAsync(
            Placement placement,
            CollisionPolicy collisionPolicy,
            CancellationToken cancellationToken) {
            VerifyDestinationRoot(placement.DestinationRoot);
            HashSet<string> directories = [];
            foreach(PlacementFile file in placement.Files.OrderBy(f => f.Order)) {
                cancellationToken.ThrowIfCancellationRequested();
                try {
                    switch(file.State) {
                        case PlacementFileState.Installed:
                            VerifyInstalled(file);
                            break;
                        case PlacementFileState.Skipped:
                            logger.LogDebug("File skipped: {Destination}", file.Destination);
                            break;
                        case PlacementFileState.Staged:
                            await ResumeStagedAsync(file, cancellationToken);
                            directories.Add(DirectoryOf(file.Destination));
                            logger.LogDebug("File installed: {Destination}", file.Destination);
                            break;
                        default:
                            if(await ApplyPendingAsync(placement, file, collisionPolicy, cancellationToken)) {
                                directories.Add(DirectoryOf(file.Destination));
                                logger.LogDebug("File installed: {Destination}", file.Destination);
                            }

                            break;
                    }
                } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                    throw FileSystemError(file.Destination, ex);
                }
            }

            foreach(string directory in directories) {
                fileSystem.FlushDirectory(directory);
            }

            logger.LogInformation(
                "Placement {PlacementId} finished: {Installed} files installed, {Skipped} skipped",
                placement.Id,
                placement.Files.Count(f => f.State == PlacementFileState.Installed),
                placement.Files.Count(f => f.State == PlacementFileState.Skipped));
        }

        public async Task RollbackAsync(Placement placement, CancellationToken cancellationToken) {
            if(placement.SourceRemoved) {
                throw new PlacementException(new LocalizedText(TextCodes.RollbackSourceRemoved));
            }

            List<PlacementFile> active = placement.Files
                .Where(f => f.State is PlacementFileState.Staged or PlacementFileState.Installed)
                .OrderByDescending(f => f.Order)
                .ToList();
            foreach(PlacementFile file in active) {
                try {
                    VerifyRollbackSource(file);
                    VerifyRollbackDestination(file);
                } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                    throw FileSystemError(file.Destination, ex);
                }
            }

            foreach(PlacementFile file in active) {
                cancellationToken.ThrowIfCancellationRequested();
                try {
                    VerifyRollbackSource(file);
                    VerifyRollbackDestination(file);
                    fileSystem.DeleteFile(file.Destination);
                    string temp = TempPath(file);
                    if(fileSystem.FileExists(temp)) {
                        fileSystem.DeleteFile(temp);
                    }
                } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                    throw FileSystemError(file.Destination, ex);
                }

                file.State = PlacementFileState.RolledBack;
                await repository.SaveFileAsync(file, cancellationToken);
                logger.LogDebug("File rolled back: {Destination}", file.Destination);
            }

            foreach(string directory in active.Select(f => DirectoryOf(f.Destination)).Distinct()) {
                try {
                    fileSystem.DeleteEmptyDirectories(directory, placement.DestinationRoot);
                } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                    throw FileSystemError(directory, ex);
                }
            }
        }

        static PlacementException FileSystemError(string path, Exception exception) {
            return new PlacementException(
                new LocalizedText(TextCodes.FileSystemError, ("path", path), ("error", exception.Message)));
        }

        void VerifyDestinationRoot(string path) {
            try {
                if(!fileSystem.DirectoryExists(path)) {
                    throw new PlacementException(new LocalizedText(TextCodes.DestinationDirNotFound, ("path", path)));
                }
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                throw FileSystemError(path, ex);
            }
        }

        void VerifyRollbackSource(PlacementFile file) {
            FileFingerprint? source = fileSystem.GetFingerprint(file.Source);
            if(source == null || source != file.SourceFingerprint) {
                throw new PlacementException(new LocalizedText(TextCodes.RollbackSingleCopy, ("path", file.Source)));
            }
        }

        void VerifyRollbackDestination(PlacementFile file) {
            FileFingerprint? destination = fileSystem.GetFingerprint(file.Destination);
            if(destination != null && destination != file.ResultFingerprint) {
                throw new PlacementException(new LocalizedText(TextCodes.RollbackDestinationChanged, ("path", file.Destination)));
            }
        }

        void VerifyInstalled(PlacementFile file) {
            if(fileSystem.GetFingerprint(file.Destination) != file.ResultFingerprint) {
                throw new PlacementException(new LocalizedText(TextCodes.InstalledChanged, ("path", file.Destination)));
            }
        }

        async Task<bool> ApplyPendingAsync(
            Placement placement,
            PlacementFile file,
            CollisionPolicy collisionPolicy,
            CancellationToken cancellationToken) {
            FileFingerprint? sourceBefore = fileSystem.GetFingerprint(file.Source);
            if(sourceBefore == null || sourceBefore.Length != file.Length) {
                throw new PlacementException(new LocalizedText(TextCodes.SourceMissing, ("path", file.Source)));
            }

            if(fileSystem.FileExists(file.Destination)) {
                switch(collisionPolicy) {
                    case CollisionPolicy.Skip:
                        file.State = PlacementFileState.Skipped;
                        await repository.SaveFileAsync(file, cancellationToken);
                        logger.LogDebug("File skipped: {Destination}", file.Destination);
                        return false;
                    case CollisionPolicy.AddSuffix:
                        file.Destination = FindFreeDestination(placement, file.Destination);
                        break;
                    default:
                        throw new PlacementException(new LocalizedText(TextCodes.DestinationBusy, ("path", file.Destination)));
                }
            }

            string temp = TempPath(file);
            fileSystem.CreateDirectory(DirectoryOf(file.Destination));
            if(fileSystem.FileExists(temp)) {
                fileSystem.DeleteFile(temp);
            }

            if(file.Action == FileAction.Copy) {
                await fileSystem.CopyAsync(file.Source, temp, cancellationToken);
            } else {
                fileSystem.CreateHardLink(file.Source, temp);
            }

            FileFingerprint? sourceAfter = fileSystem.GetFingerprint(file.Source);
            FileFingerprint? staged = fileSystem.GetFingerprint(temp);
            if(sourceAfter != sourceBefore || staged != sourceAfter) {
                fileSystem.DeleteFile(temp);
                throw new PlacementException(new LocalizedText(TextCodes.SourceChangedDuringApply, ("path", file.Source)));
            }

            file.SourceFingerprint = sourceAfter;
            file.ResultFingerprint = staged;
            file.State = PlacementFileState.Staged;
            await repository.SaveFileAsync(file, cancellationToken);

            fileSystem.MoveNoReplace(temp, file.Destination);
            file.State = PlacementFileState.Installed;
            await repository.SaveFileAsync(file, cancellationToken);
            return true;
        }

        async Task ResumeStagedAsync(PlacementFile file, CancellationToken cancellationToken) {
            string temp = TempPath(file);
            FileFingerprint? stagedNow = fileSystem.GetFingerprint(temp);
            FileFingerprint? destination = fileSystem.GetFingerprint(file.Destination);
            if(stagedNow != null && stagedNow == file.ResultFingerprint) {
                if(destination == null) {
                    fileSystem.MoveNoReplace(temp, file.Destination);
                } else if(destination == file.ResultFingerprint) {
                    fileSystem.DeleteFile(temp);
                } else {
                    throw new PlacementException(new LocalizedText(TextCodes.DestinationBusy, ("path", file.Destination)));
                }
            } else if(stagedNow != null || destination == null || destination != file.ResultFingerprint) {
                throw new PlacementException(new LocalizedText(TextCodes.StagedLost, ("path", file.Destination)));
            }

            file.State = PlacementFileState.Installed;
            await repository.SaveFileAsync(file, cancellationToken);
        }

        string FindFreeDestination(Placement placement, string destination) {
            string directory = DirectoryOf(destination);
            string name = destination[(directory.Length + 1)..];
            string extension = Path.GetExtension(name);
            string stem = name[..^extension.Length];
            for(int number = 2; ; number++) {
                string candidate = $"{directory}/{stem} ({number}){extension}";
                if(!fileSystem.FileExists(candidate) && placement.Files.All(f => f.Destination != candidate)) {
                    return candidate;
                }
            }
        }

        static string TempPath(PlacementFile file) {
            return $"{DirectoryOf(file.Destination)}/.stowage-{file.Id:N}.part";
        }

        static string DirectoryOf(string path) {
            return path[..path.LastIndexOf('/')];
        }
    }
}
