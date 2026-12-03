using Stowage.Core.Classification;
using Stowage.Core.Settings;
using Stowage.Core.Torrents;

namespace Stowage.Core.Planning {
    public static class PlacementPlanBuilder {
        const string DestinationMissingFormat = "Укажите папку назначения в категории «{0}».";
        const string OutsideMappingFormat = "Папка раздачи {0} вне папки загрузок Transmission {1}.";
        const string AllFilteredMessage = "Все файлы раздачи отфильтрованы.";
        const string DuplicateFormat = "Два файла попадают в один путь: {0}.";
        const string DirectoryClashFormat = "Файл {0} совпадает с папкой другого файла.";
        const string MismatchWarningFormat = "Имя не подошло под разбор категории «{0}»: {1} {2} разложено как в раздаче.";
        const string MoveNeedsAllFormat = "Перемещение требует разложить все файлы раздачи: пропущено {0}.";

        public static PlacementPlan Build(TorrentDto torrent, Category category, StowageSettings settings) {
            if(string.IsNullOrWhiteSpace(category.Destination)) {
                return Fail(category, [], string.Format(DestinationMissingFormat, category.Name));
            }

            string? sourceDir = PathMapper.ToLibrarySource(settings.PathMapping, torrent.DownloadDir);
            if(sourceDir == null) {
                return Fail(
                    category,
                    [],
                    string.Format(OutsideMappingFormat, torrent.DownloadDir, settings.PathMapping.TransmissionDownloadDir));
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
                string error = skippedFiles.FirstOrDefault(s => s.Reason == SkipReason.TemplateFailed)?.Detail
                    ?? AllFilteredMessage;
                return Fail(category, skippedFiles, error);
            }

            string? conflict = FindConflict(files);
            if(conflict != null) {
                return Fail(category, skippedFiles, conflict);
            }

            bool coversAllFiles = skippedFiles.Count == 0;
            if(category.Action == FileAction.Move && !coversAllFiles) {
                return Fail(category, skippedFiles, string.Format(MoveNeedsAllFormat, skippedFiles.Count));
            }

            string? warning = preservedCount > 0
                ? string.Format(MismatchWarningFormat, category.Name, preservedCount, FileWord(preservedCount))
                : null;
            return new PlacementPlan(category.Id, category.Destination, files, skippedFiles, coversAllFiles, null, warning);
        }

        static string FileWord(int count) {
            int lastTwo = count % 100;
            int last = count % 10;
            if(last == 1 && lastTwo != 11) {
                return "файл";
            }

            return last is >= 2 and <= 4 && lastTwo is < 12 or > 14 ? "файла" : "файлов";
        }

        static PlacementPlan Fail(Category category, IReadOnlyList<SkippedFile> skippedFiles, string error) {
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

            string? nameError = LibraryPathValidator.Validate(file.Path);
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
                    TemplateRenderResult rendered = PathTemplateRenderer.Render(category, torrent.Name, file.Path);
                    if(rendered.Error == null) {
                        string tail = category.KeepSubfolders ? file.Path[(file.Path.IndexOf('/') + 1)..] : fileName;
                        relative = rendered.Path + "/" + tail;
                    } else if(category.NameMismatchPolicy == NameMismatchPolicy.PreserveStructure) {
                        relative = file.Path;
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
            string? pathError = LibraryPathValidator.Validate(source) ?? LibraryPathValidator.Validate(destination);
            if(pathError != null) {
                return new SkippedFile(file.Path, SkipReason.InvalidName, pathError);
            }

            FileAction action = category.Action == FileAction.Move ? FileAction.Hardlink : category.Action;
            planned = new PlannedFile(source, destination, action, file.Length);
            return null;
        }

        static string? FindConflict(IReadOnlyList<PlannedFile> files) {
            HashSet<string> destinations = [];
            foreach(PlannedFile file in files) {
                if(!destinations.Add(file.Destination)) {
                    return string.Format(DuplicateFormat, file.Destination);
                }
            }

            foreach(PlannedFile file in files) {
                for(int i = file.Destination.IndexOf('/'); i >= 0; i = file.Destination.IndexOf('/', i + 1)) {
                    string directory = file.Destination[..i];
                    if(destinations.Contains(directory)) {
                        return string.Format(DirectoryClashFormat, directory);
                    }
                }
            }

            return null;
        }
    }
}
