using Stowage.Core.Classification;
using Stowage.Core.Planning;

namespace Stowage.Core.Settings {
    public static class DefaultSettingsBuilder {
        static readonly Guid SeriesId = new("2cb9e854-07db-4a67-9a51-590cc4cbef8b");
        static readonly Guid MoviesId = new("dbc26002-8e00-4c97-9804-6b4b8fd5246d");
        static readonly Guid MusicId = new("61a81e40-c541-46ae-b3e2-7e299860aca7");
        static readonly Guid BooksId = new("1ae01c42-4a0f-4f1d-9786-6dd9fd95c095");

        public static StowageSettings Build() {
            return new StowageSettings(
                0,
                new TransmissionConnection("", "", ""),
                ProcessingMode.DryRun,
                new PathMapping("/downloads", "Downloads"),
                60,
                new CleanupPolicy(CleanupKind.Never, null, null),
                90,
                [
                    SeriesPreset(BuildCategory(SeriesId, "TV Shows", CategoryLayout.Template, true)),
                    MoviePreset(BuildCategory(MoviesId, "Movies", CategoryLayout.Template, true)),
                    MusicPreset(BuildCategory(MusicId, "Music", CategoryLayout.Template, false)),
                    BookPreset(BuildCategory(BooksId, "Books", CategoryLayout.Template, false))
                ],
                [
                    BuildLabelRule("c15dfbfa-dbda-47d6-b451-e08ae2352a8d", "Label series", "series", SeriesId),
                    BuildLabelRule("053d9cfe-c259-437e-a10e-030c12053786", "Label movies", "movies", MoviesId),
                    BuildLabelRule("b7efd771-63da-4107-a305-edfa87937ae4", "Label music", "music", MusicId),
                    BuildLabelRule("4d940d5a-96ba-4d3b-afa1-567d2480501d", "Label books", "books", BooksId),
                    BuildRule("abbce55e-413b-4c16-8379-2d295e6375db", "Music", MusicId, "", FileExtensions.Audio, null),
                    BuildRule("4ccfa97f-f6ff-4a51-83bf-0e89083c95dd", "Books", BooksId, "", FileExtensions.Books, null),
                    BuildRule(
                        "2ce29baa-73ca-4ec2-abdb-6d7566239d2a",
                        "TV episode by season number",
                        SeriesId,
                        EpisodeInfoParser.Pattern,
                        FileExtensions.Video,
                        null),
                    BuildRule("a4d59ac4-749c-4b52-a587-496876e49aaf", "Blu-ray", MoviesId, "(^|/)BDMV/STREAM/", [], null),
                    BuildRule("1e53eba5-ccf0-405b-840f-abc31aad3e74", "Movie — single video file", MoviesId, "", FileExtensions.Video, 1)
                ]);
        }

        static Category SeriesPreset(Category category) {
            return category with {
                Template = "{title}/Season {season:00}",
                NamePattern = "",
                MatchEachFile = false,
                KeepSubfolders = false,
                NameMismatchPolicy = NameMismatchPolicy.PreserveStructure
            };
        }

        static Category MoviePreset(Category category) {
            return category with {
                Template = "{title} ({year})",
                NamePattern = @"^(?<title>.+)[ ._(\[]+(?<year>(?:19|20)[0-9]{2})(?![0-9])",
                MatchEachFile = false,
                KeepSubfolders = true,
                NameMismatchPolicy = NameMismatchPolicy.PreserveStructure
            };
        }

        static Category MusicPreset(Category category) {
            return category with {
                Template = "{artist}/{year} - {album}",
                NamePattern = @"^(?<artist>.+?) - (?<album>.+?) \((?<year>[0-9]{4})\)",
                MatchEachFile = false,
                KeepSubfolders = true,
                NameMismatchPolicy = NameMismatchPolicy.PreserveStructure
            };
        }

        static Category BookPreset(Category category) {
            return category with {
                Template = "{author}",
                NamePattern = @"^(?<author>.+?) - (?<title>.+?)(?:\.(?:epub|fb2|mobi|azw3|djvu|pdf))?$",
                MatchEachFile = false,
                KeepSubfolders = true,
                NameMismatchPolicy = NameMismatchPolicy.PreserveStructure
            };
        }

        static Category BuildCategory(Guid id, string name, CategoryLayout layout, bool skipExtras) {
            return new Category(
                id,
                name,
                "",
                layout,
                "",
                "",
                false,
                false,
                NameMismatchPolicy.Skip,
                FileAction.Hardlink,
                CollisionPolicy.Fail,
                [],
                skipExtras,
                0,
                null);
        }

        static ClassificationRule BuildLabelRule(string id, string name, string label, Guid categoryId) {
            return new ClassificationRule(new Guid(id), name, true, categoryId, [label], "", "", [], 0, null);
        }

        static ClassificationRule BuildRule(
            string id,
            string name,
            Guid categoryId,
            string namePattern,
            IReadOnlyList<string> extensions,
            int? maxMatchingFiles) {
            return new ClassificationRule(
                new Guid(id),
                name,
                true,
                categoryId,
                [],
                "",
                namePattern,
                extensions,
                extensions.Count > 0 ? 80 : 0,
                maxMatchingFiles);
        }
    }
}
