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
            List<PlacementFile> active = ActiveFiles(placement)
                .OrderByDescending(f => f.Order)
                .ToList();
            ValidateRollback(placement);

            foreach(PlacementFile file in active) {
                cancellationToken.ThrowIfCancellationRequested();
                try {
                    if(VerifyRollbackDestination(file.Destination, file.ResultFingerprint)) {
                        VerifyRollbackSource(file);
                        fileSystem.DeleteFile(file.Destination);
                    }
                    string temp = TempPath(file);
                    if(VerifyRollbackDestination(temp, file.ResultFingerprint)) {
                        VerifyRollbackSource(file);
                        fileSystem.DeleteFile(temp);
                    }

                    if(file.State == PlacementFileState.Staged) {
                        string scratch = RebuildPath(file);
                        if(fileSystem.FileExists(scratch)) {
                            VerifyRollbackSource(file);
                            fileSystem.DeleteFile(scratch);
                        }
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

        public void ValidateRollback(Placement placement) {
            foreach(PlacementFile file in ActiveFiles(placement)) {
                try {
                    VerifyRollbackSource(file);
                    VerifyRollbackDestination(file.Destination, file.ResultFingerprint);
                    VerifyRollbackDestination(TempPath(file), file.ResultFingerprint);
                } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                    throw FileSystemError(file.Destination, ex);
                }
            }
        }

        public (bool SourceMissing, bool DestinationMissing, LocalizedText? RollbackError) InspectFile(
            PlacementFile file,
            bool inspectRollback) {
            bool installed = file.State == PlacementFileState.Installed;
            if(!inspectRollback || file.State is not (PlacementFileState.Staged or PlacementFileState.Installed)) {
                return (IsMissing(file.Source), installed && IsMissing(file.Destination), null);
            }

            (FileFingerprint? source, LocalizedText? sourceError) = InspectFingerprint(file.Source);
            (FileFingerprint? destination, LocalizedText? destinationError) = InspectFingerprint(file.Destination);
            LocalizedText? error = sourceError ?? destinationError;
            if(error == null) {
                try {
                    VerifyRollbackSource(file, source);
                    VerifyRollbackDestination(file.Destination, file.ResultFingerprint, destination);
                    VerifyRollbackDestination(TempPath(file), file.ResultFingerprint);
                } catch(PlacementException ex) {
                    error = ex.Text;
                } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                    error = FileSystemError(TempPath(file), ex).Text;
                }
            }

            return (sourceError == null && source == null, installed && destinationError == null && destination == null, error);
        }

        (FileFingerprint? Fingerprint, LocalizedText? Error) InspectFingerprint(string path) {
            try {
                return (fileSystem.GetFingerprint(path), null);
            } catch(PlacementException ex) {
                return (null, ex.Text);
            } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {
                return (null, FileSystemError(path, ex).Text);
            }
        }

        bool IsMissing(string path) {
            try {
                return !fileSystem.FileExists(path);
            } catch(Exception ex) when(ex is PlacementException or IOException or UnauthorizedAccessException) {
                return false;
            }
        }

        static IEnumerable<PlacementFile> ActiveFiles(Placement placement) {
            return placement.Files.Where(f => f.State is PlacementFileState.Staged or PlacementFileState.Installed);
        }

        static PlacementException FileSystemError(string path, Exception exception) {
            return new PlacementException(
                new LocalizedText(TextCodes.FileSystemError, ("path", path), ("error", exception.Message)));
        }

        void VerifyRollbackSource(PlacementFile file) {
            VerifyRollbackSource(file, fileSystem.GetFingerprint(file.Source));
        }

        static void VerifyRollbackSource(PlacementFile file, FileFingerprint? source) {
            if(source == null || source != file.SourceFingerprint) {
                throw new PlacementException(new LocalizedText(TextCodes.RollbackSingleCopy, ("path", file.Source)));
            }
        }

        bool VerifyRollbackDestination(string path, FileFingerprint? expected) {
            return VerifyRollbackDestination(path, expected, fileSystem.GetFingerprint(path));
        }

        static bool VerifyRollbackDestination(string path, FileFingerprint? expected, FileFingerprint? destination) {
            if(destination != null && destination != expected) {
                throw new PlacementException(new LocalizedText(TextCodes.RollbackDestinationChanged, ("path", path)));
            }

            return destination != null;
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

            await CreateStagingFileAsync(file, temp, cancellationToken);
            if(fileSystem.GetFingerprint(file.Source) != sourceBefore || fileSystem.GetFingerprint(temp) != sourceBefore) {
                fileSystem.DeleteFile(temp);
                throw new PlacementException(new LocalizedText(TextCodes.SourceChangedDuringApply, ("path", file.Source)));
            }

            file.SourceFingerprint = sourceBefore;
            file.ResultFingerprint = sourceBefore;
            file.State = PlacementFileState.Staged;
            await repository.SaveFileAsync(file, cancellationToken);

            fileSystem.MoveNoReplace(temp, file.Destination);
            file.State = PlacementFileState.Installed;
            await repository.SaveFileAsync(file, cancellationToken);
            return true;
        }

        async Task CreateStagingFileAsync(PlacementFile file, string temp, CancellationToken cancellationToken) {
            if(file.Action == FileAction.Copy) {
                await fileSystem.CopyAsync(file.Source, temp, cancellationToken);
            } else {
                fileSystem.CreateHardLink(file.Source, temp);
            }
        }

        async Task ResumeStagedAsync(PlacementFile file, CancellationToken cancellationToken) {
            string temp = TempPath(file);
            FileFingerprint? stagedNow = fileSystem.GetFingerprint(temp);
            FileFingerprint? destination = fileSystem.GetFingerprint(file.Destination);
            if(stagedNow == null && destination == null) {
                await RebuildStagedAsync(file, cancellationToken);
            } else if(stagedNow != null && stagedNow == file.ResultFingerprint) {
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

        async Task RebuildStagedAsync(PlacementFile file, CancellationToken cancellationToken) {
            string scratch = RebuildPath(file);
            FileFingerprint? staged = fileSystem.GetFingerprint(scratch);
            if(staged == null || staged != file.ResultFingerprint) {
                if(file.SourceFingerprint is not { } expected || expected != file.ResultFingerprint
                    || expected != fileSystem.GetFingerprint(file.Source)) {
                    throw new PlacementException(new LocalizedText(TextCodes.StagedLost, ("path", file.Destination)));
                }

                fileSystem.CreateDirectory(DirectoryOf(file.Destination));
                if(staged != null) {
                    fileSystem.DeleteFile(scratch);
                }

                await CreateStagingFileAsync(file, scratch, cancellationToken);
                if(fileSystem.GetFingerprint(scratch) != expected) {
                    throw new PlacementException(new LocalizedText(TextCodes.SourceChangedDuringApply, ("path", file.Source)));
                }
            }

            fileSystem.MoveNoReplace(scratch, file.Destination);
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

        static string RebuildPath(PlacementFile file) {
            return TempPath(file) + ".rebuild";
        }

        static string DirectoryOf(string path) {
            return path[..path.LastIndexOf('/')];
        }
    }
}
