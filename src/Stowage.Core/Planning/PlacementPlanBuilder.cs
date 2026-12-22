using System.Globalization;
using Stowage.Core.Classification;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Core.Planning {
    public static class PlacementPlanBuilder {
        public static PlacementPlan Build(TorrentDto torrent, Category category, StowageSettings settings) {
            if(string.IsNullOrWhiteSpace(category.Destination)) {
                return Fail(category, [], new LocalizedText(TextCodes.CategoryDestinationMissing, ("category", category.Name)));
            }

            string? sourceDir = PathMapper.ToLibrarySource(settings.PathMapping, torrent.DownloadDir);
            if(sourceDir == null) {
                return Fail(
                    category,
                    [],
                    new LocalizedText(
                        TextCodes.OutsideDownloadDir,
                        ("path", torrent.DownloadDir),
                        ("downloadDir", settings.PathMapping.TransmissionDownloadDir)));
            }

            List<PlannedFile> files = [];
            List<SkippedFile> skippedFiles = [];
            int preservedCount = 0;
            foreach(TorrentFileDto file in torrent.Files) {
                SkippedFile? skipped = PlanFile(torrent, category, sourceDir, file, out PlannedFile? planned, out bool preserved);
                if(planned != null) {
                    files.Add(planned);
                    if(preserved) {
                        preservedCount++;
                    }
                } else if(skipped != null) {
                    skippedFiles.Add(skipped);
                }
            }

            if(files.Count == 0) {
                LocalizedText error = skippedFiles.FirstOrDefault(s => s.Reason == SkipReason.TemplateFailed)?.Detail
                    ?? new LocalizedText(TextCodes.AllFilesFiltered);
                return Fail(category, skippedFiles, error);
            }

            LocalizedText? conflict = FindConflict(files);
            if(conflict != null) {
                return Fail(category, skippedFiles, conflict);
            }

            bool coversAllFiles = skippedFiles.Count == 0;
            if(category.Action == FileAction.Move && !coversAllFiles) {
                return Fail(
                    category,
                    skippedFiles,
                    new LocalizedText(TextCodes.MoveNeedsAllFiles, ("count", skippedFiles.Count.ToString(CultureInfo.InvariantCulture))));
            }

            LocalizedText? warning = preservedCount > 0
                ? new LocalizedText(
                    TextCodes.NameMismatch,
                    ("category", category.Name),
                    ("count", preservedCount.ToString(CultureInfo.InvariantCulture)))
                : null;
            return new PlacementPlan(category.Id, category.Destination, files, skippedFiles, coversAllFiles, null, warning);
        }

        static PlacementPlan Fail(Category category, IReadOnlyList<SkippedFile> skippedFiles, LocalizedText error) {
            return new PlacementPlan(category.Id, category.Destination, [], skippedFiles, false, error, null);
        }

        static SkippedFile? PlanFile(
            TorrentDto torrent,
            Category category,
            string sourceDir,
            TorrentFileDto file,
            out PlannedFile? planned,
            out bool preserved) {
            planned = null;
            preserved = false;
            if(!file.Wanted) {
                return new SkippedFile(file.Path, SkipReason.NotWanted, null);
            }

            LocalizedText? nameError = LibraryPathValidator.Validate(file.Path);
            if(nameError != null) {
                return new SkippedFile(file.Path, SkipReason.InvalidName, nameError);
            }

            if(category.IncludeExtensions.Count > 0
                && !category.IncludeExtensions.Contains(FileExtensions.Of(file.Path), StringComparer.OrdinalIgnoreCase)) {
                return new SkippedFile(file.Path, SkipReason.ExtensionFiltered, null);
            }

            if(category.SkipExtras && ExtraFileDetector.IsExtra(file.Path)) {
                return new SkippedFile(file.Path, SkipReason.Extra, null);
            }

            if(file.Length < category.MinFileSizeMiB * 1024L * 1024L) {
                return new SkippedFile(file.Path, SkipReason.TooSmall, null);
            }

            string fileName = file.Path[(file.Path.LastIndexOf('/') + 1)..];
            string relative;
            switch(category.Layout) {
                case CategoryLayout.Flatten:
                    relative = fileName;
                    break;
                case CategoryLayout.Template:
                    string innerPath = file.Path[(file.Path.IndexOf('/') + 1)..];
                    TemplateRenderResult rendered = PathTemplateRenderer.Render(category, torrent.Name, file.Path);
                    if(rendered.Error == null) {
                        string tail = category.KeepSubfolders ? innerPath : fileName;
                        relative = rendered.Path + "/" + tail;
                    } else if(category.NameMismatchPolicy == NameMismatchPolicy.PreserveStructure) {
                        relative = rendered.ShowFolder == null || innerPath == file.Path
                            ? file.Path
                            : rendered.ShowFolder + "/" + innerPath;
                        preserved = true;
                    } else {
                        return new SkippedFile(file.Path, SkipReason.TemplateFailed, rendered.Error);
                    }

                    break;
                default:
                    relative = file.Path;
                    break;
            }

            string source = sourceDir + "/" + file.Path;
            string destination = category.Destination + "/" + relative;
            LocalizedText? pathError = LibraryPathValidator.Validate(source) ?? LibraryPathValidator.Validate(destination);
            if(pathError != null) {
                return new SkippedFile(file.Path, SkipReason.InvalidName, pathError);
            }

            FileAction action = category.Action == FileAction.Move ? FileAction.Hardlink : category.Action;
            planned = new PlannedFile(source, destination, action, file.Length);
            return null;
        }

        static LocalizedText? FindConflict(IReadOnlyList<PlannedFile> files) {
            HashSet<string> destinations = [];
            foreach(PlannedFile file in files) {
                if(!destinations.Add(file.Destination)) {
                    return new LocalizedText(TextCodes.DuplicateDestination, ("path", file.Destination));
                }
            }

            foreach(PlannedFile file in files) {
                for(int i = file.Destination.IndexOf('/'); i >= 0; i = file.Destination.IndexOf('/', i + 1)) {
                    string directory = file.Destination[..i];
                    if(destinations.Contains(directory)) {
                        return new LocalizedText(TextCodes.DirectoryClash, ("path", directory));
                    }
                }
            }

            return null;
        }
    }
}
