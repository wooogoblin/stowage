using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Stowage.Core.Classification;
using Stowage.Core.Planning;
using Stowage.Core.Settings;
using Stowage.Core.Torrents;

namespace Stowage.Core.Tests.Settings {
    [TestFixture]
    public class DefaultSettingsBuilderTests {
        static readonly StowageSettings Settings = DefaultSettingsBuilder.Build();
        static readonly TorrentClassifier Classifier = new(NullLogger<TorrentClassifier>.Instance);

        static (string? Category, string? Rule) Classify(TorrentDto torrent) {
            ClassificationResult result = Classifier.Classify(torrent, Settings.Rules);
            string? category = Settings.Categories.SingleOrDefault(c => c.Id == result.CategoryId)?.Name;
            return (category, result.RuleName);
        }

        [Test]
        public void Build_DefaultSettings_PassValidator_Test() {
            Assert.That(StowageSettingsValidator.Validate(Settings), Is.Empty);
        }

        [Test]
        public void Build_CalledTwice_ReturnsSameIds_Test() {
            StowageSettings second = DefaultSettingsBuilder.Build();

            Assert.That(second.Categories.Select(c => c.Id), Is.EqualTo(Settings.Categories.Select(c => c.Id)));
            Assert.That(second.Rules.Select(r => r.Id), Is.EqualTo(Settings.Rules.Select(r => r.Id)));
        }

        [Test]
        public void Build_GeneralSettings_AreSafeFirstRunValues_Test() {
            Assert.That(Settings.Revision, Is.EqualTo(0));
            Assert.That(Settings.Mode, Is.EqualTo(ProcessingMode.DryRun));
            Assert.That(Settings.PathMapping, Is.EqualTo(new PathMapping("/downloads", "Downloads")));
            Assert.That(Settings.PollIntervalSeconds, Is.EqualTo(60));
            Assert.That(Settings.DefaultCleanup, Is.EqualTo(new CleanupPolicy(CleanupKind.Never, null, null)));
            Assert.That(Settings.RetentionDays, Is.EqualTo(90));
        }

        static readonly Guid SeriesId = new("2cb9e854-07db-4a67-9a51-590cc4cbef8b");
        static readonly Guid MoviesId = new("dbc26002-8e00-4c97-9804-6b4b8fd5246d");
        static readonly Guid MusicId = new("61a81e40-c541-46ae-b3e2-7e299860aca7");
        static readonly Guid BooksId = new("1ae01c42-4a0f-4f1d-9786-6dd9fd95c095");

        static string Json(object value) {
            return JsonSerializer.Serialize(value, StowageJson.Options);
        }

        static Category ExpectedCategory(
            Guid id,
            string name,
            CategoryLayout layout,
            string template,
            string namePattern,
            bool keepSubfolders,
            NameMismatchPolicy policy,
            bool skipExtras) {
            return new Category(
                id,
                name,
                "",
                layout,
                template,
                namePattern,
                false,
                keepSubfolders,
                policy,
                FileAction.Hardlink,
                CollisionPolicy.Fail,
                [],
                skipExtras,
                0,
                null);
        }

        static ClassificationRule ExpectedLabelRule(string id, string name, string label, Guid categoryId) {
            return new ClassificationRule(new Guid(id), name, true, categoryId, [label], "", "", [], 0, null);
        }

        static ClassificationRule ExpectedRule(
            string id,
            string name,
            Guid categoryId,
            string namePattern,
            string[] extensions,
            int share,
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
                share,
                maxMatchingFiles);
        }

        [Test]
        public void Build_Categories_AreFourWithPresetsAndEmptyDestinations_Test() {
            Category[] expected = [
                ExpectedCategory(
                    SeriesId,
                    "TV Shows",
                    CategoryLayout.Template,
                    "{title}/Season {season:00}",
                    "",
                    false,
                    NameMismatchPolicy.PreserveStructure,
                    true),
                ExpectedCategory(
                    MoviesId,
                    "Movies",
                    CategoryLayout.Template,
                    "{title} ({year})",
                    @"^(?<title>.+)[ ._(\[]+(?<year>(?:19|20)[0-9]{2})(?![0-9])",
                    true,
                    NameMismatchPolicy.PreserveStructure,
                    true),
                ExpectedCategory(
                    MusicId,
                    "Music",
                    CategoryLayout.Template,
                    "{artist}/{year} - {album}",
                    @"^(?<artist>.+?) - (?<album>.+?) \((?<year>[0-9]{4})\)",
                    true,
                    NameMismatchPolicy.PreserveStructure,
                    false),
                ExpectedCategory(
                    BooksId,
                    "Books",
                    CategoryLayout.Template,
                    "{author}",
                    @"^(?<author>.+?) - (?<title>.+?)(?:\.(?:epub|fb2|mobi|azw3|djvu|pdf))?$",
                    true,
                    NameMismatchPolicy.PreserveStructure,
                    false)
            ];

            Assert.That(Settings.Categories.Select(Json), Is.EqualTo(expected.Select(Json)));
        }

        [Test]
        public void Build_Rules_AreNineInDocumentedOrderWithExactConditions_Test() {
            ClassificationRule[] expected = [
                ExpectedLabelRule("c15dfbfa-dbda-47d6-b451-e08ae2352a8d", "Label series", "series", SeriesId),
                ExpectedLabelRule("053d9cfe-c259-437e-a10e-030c12053786", "Label movies", "movies", MoviesId),
                ExpectedLabelRule("b7efd771-63da-4107-a305-edfa87937ae4", "Label music", "music", MusicId),
                ExpectedLabelRule("4d940d5a-96ba-4d3b-afa1-567d2480501d", "Label books", "books", BooksId),
                ExpectedRule(
                    "abbce55e-413b-4c16-8379-2d295e6375db",
                    "Music",
                    MusicId,
                    "",
                    ["flac", "mp3", "m4a", "aac", "wav", "ogg", "opus", "ape", "alac", "wma"],
                    80,
                    null),
                ExpectedRule(
                    "4ccfa97f-f6ff-4a51-83bf-0e89083c95dd",
                    "Books",
                    BooksId,
                    "",
                    ["epub", "fb2", "mobi", "azw3", "djvu", "pdf"],
                    80,
                    null),
                ExpectedRule(
                    "2ce29baa-73ca-4ec2-abdb-6d7566239d2a",
                    "TV episode by season number",
                    SeriesId,
                    EpisodeInfoParser.Pattern,
                    ["mkv", "mp4", "avi", "mov", "m4v", "webm", "m2ts", "ts", "mpg", "mpeg", "wmv"],
                    80,
                    null),
                ExpectedRule("a4d59ac4-749c-4b52-a587-496876e49aaf", "Blu-ray", MoviesId, "(^|/)BDMV/STREAM/", [], 0, null),
                ExpectedRule(
                    "1e53eba5-ccf0-405b-840f-abc31aad3e74",
                    "Movie — single video file",
                    MoviesId,
                    "",
                    ["mkv", "mp4", "avi", "mov", "m4v", "webm", "m2ts", "ts", "mpg", "mpeg", "wmv"],
                    80,
                    1)
            ];

            Assert.That(Settings.Rules.Select(Json), Is.EqualTo(expected.Select(Json)));
        }

        [TestCase("Dune.Part.Two.2024.2160p.UHD.BluRay.mkv", "Dune Part Two (2024)")]
        [TestCase("Blade.Runner.2049.2017.1080p.BluRay.BDMV", "Blade Runner 2049 (2017)")]
        [TestCase("2001.A.Space.Odyssey.1968.1080p", "2001 A Space Odyssey (1968)")]
        [TestCase("Heat (1995) [1080p]", "Heat (1995)")]
        public void Build_MoviePattern_TakesTitleAndLastYear_Test(string torrentName, string expected) {
            Category movies = Settings.Categories.Single(c => c.Id == MoviesId);

            Assert.That(
                PathTemplateRenderer.Render(movies, torrentName, torrentName + "/movie.mkv"),
                Is.EqualTo(new TemplateRenderResult(expected, null)));
        }

        [Test]
        public void Build_MoviePattern_NameWithoutYear_FailsToPreserveStructure_Test() {
            Category movies = Settings.Categories.Single(c => c.Id == MoviesId);

            TemplateRenderResult result = PathTemplateRenderer.Render(movies, "Home.Video.1080p", "Home.Video.1080p.mkv");

            Assert.That(result.Path, Is.Null);
            Assert.That(movies.NameMismatchPolicy, Is.EqualTo(NameMismatchPolicy.PreserveStructure));
        }

        [Test]
        public void Build_PresetNamePatterns_MatchTypicalNames_Test() {
            Category music = Settings.Categories.Single(c => c.Name == "Music");
            Category books = Settings.Categories.Single(c => c.Name == "Books");

            Assert.That(
                PathTemplateRenderer.Render(music, "Metallica - Ride the Lightning (1984) [FLAC]", "x.flac"),
                Is.EqualTo(new TemplateRenderResult("Metallica/1984 - Ride the Lightning", null)));
            Assert.That(
                PathTemplateRenderer.Render(books, "Stephen King - It.fb2", "Stephen King - It.fb2"),
                Is.EqualTo(new TemplateRenderResult("Stephen King", null)));
        }

        [Test]
        public void Classify_SingleEpisode_ReturnsSeries_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Severance.S02E03.1080p.WEB-DL")
                .WithFile("Severance.S02E03.1080p.WEB-DL.mkv", 2800 * TorrentBuilder.MiB)
                .WithFile("Severance.S02E03.1080p.WEB-DL.nfo", 4_096)
                .Build();

            Assert.That(Classify(torrent), Is.EqualTo(("TV Shows", "TV episode by season number")));
        }

        [Test]
        public void Classify_SeasonPack_ReturnsSeries_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Andor.S02.2160p.WEB-DL")
                .WithFile("Andor.S02.2160p.WEB-DL/Andor.S02E01.2160p.mkv", 9 * TorrentBuilder.GiB)
                .WithFile("Andor.S02.2160p.WEB-DL/Andor.S02E02.2160p.mkv", 9 * TorrentBuilder.GiB)
                .WithFile("Andor.S02.2160p.WEB-DL/Andor.S02E03.2160p.mkv", 8 * TorrentBuilder.GiB)
                .Build();

            Assert.That(Classify(torrent), Is.EqualTo(("TV Shows", "TV episode by season number")));
        }

        [Test]
        public void Classify_SeasonWord_ReturnsSeries_Test() {
            TorrentDto torrent = TorrentBuilder.Create("The.Last.of.Us.Season.2.1080p")
                .WithFile("The.Last.of.Us.Season.2.1080p/tlou.e01.mkv", 3 * TorrentBuilder.GiB)
                .WithFile("The.Last.of.Us.Season.2.1080p/tlou.e02.mkv", 3 * TorrentBuilder.GiB)
                .Build();

            Assert.That(Classify(torrent), Is.EqualTo(("TV Shows", "TV episode by season number")));
        }

        [Test]
        public void Classify_OldStyleEpisodeNumber_ReturnsSeries_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Firefly.1x05.DVDRip")
                .WithFile("Firefly.1x05.DVDRip.avi", 700 * TorrentBuilder.MiB)
                .Build();

            Assert.That(Classify(torrent), Is.EqualTo(("TV Shows", "TV episode by season number")));
        }

        [Test]
        public void Classify_MovieWithSingleVideoFile_ReturnsMovies_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Sicario.2015.1080p.BluRay")
                .WithFile("Sicario.2015.1080p.BluRay/Sicario.2015.1080p.BluRay.mkv", 12 * TorrentBuilder.GiB)
                .WithFile("Sicario.2015.1080p.BluRay/Sicario.2015.1080p.BluRay.nfo", 3_200)
                .Build();

            Assert.That(Classify(torrent), Is.EqualTo(("Movies", "Movie — single video file")));
        }

        [Test]
        public void Classify_MovieWithSample_ReturnsMovies_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Sicario.2015.1080p.BluRay")
                .WithFile("Sicario.2015.1080p.BluRay/Sicario.2015.1080p.BluRay.mkv", 12 * TorrentBuilder.GiB)
                .WithFile("Sicario.2015.1080p.BluRay/Sample/sample.mkv", 60 * TorrentBuilder.MiB)
                .WithFile("Sicario.2015.1080p.BluRay/Sicario.2015.1080p.BluRay.nfo", 3_200)
                .Build();

            Assert.That(Classify(torrent), Is.EqualTo(("Movies", "Movie — single video file")));
        }

        [Test]
        public void Classify_BluRayDisc_ReturnsMoviesByBlurayRule_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Dune.2021.BluRay.Remux")
                .WithFile("Dune.2021.BluRay.Remux/BDMV/STREAM/00000.m2ts", 30 * TorrentBuilder.GiB)
                .WithFile("Dune.2021.BluRay.Remux/BDMV/STREAM/00001.m2ts", 2 * TorrentBuilder.GiB)
                .WithFile("Dune.2021.BluRay.Remux/BDMV/index.bdmv", 280)
                .Build();

            Assert.That(Classify(torrent), Is.EqualTo(("Movies", "Blu-ray")));
        }

        [Test]
        public void Classify_FlacAlbum_ReturnsMusic_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Pink.Floyd.-.The.Wall.1979.FLAC")
                .WithFile("Pink.Floyd.-.The.Wall.1979.FLAC/01.In.the.Flesh.flac", 31 * TorrentBuilder.MiB)
                .WithFile("Pink.Floyd.-.The.Wall.1979.FLAC/02.The.Thin.Ice.flac", 24 * TorrentBuilder.MiB)
                .WithFile("Pink.Floyd.-.The.Wall.1979.FLAC/cover.jpg", 640 * 1024)
                .Build();

            Assert.That(Classify(torrent), Is.EqualTo(("Music", "Music")));
        }

        [Test]
        public void Classify_Books_ReturnsBooks_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Clean.Code.Collection")
                .WithFile("Clean.Code.Collection/Clean.Code.pdf", 6 * TorrentBuilder.MiB)
                .WithFile("Clean.Code.Collection/Refactoring.epub", 3 * TorrentBuilder.MiB)
                .Build();

            Assert.That(Classify(torrent), Is.EqualTo(("Books", "Books")));
        }

        [Test]
        public void Classify_MixedContent_IsNotClassified_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Mixed.Collection")
                .WithFile("Mixed.Collection/video.mkv", TorrentBuilder.GiB)
                .WithFile("Mixed.Collection/album.flac", TorrentBuilder.GiB)
                .WithFile("Mixed.Collection/book.pdf", TorrentBuilder.GiB)
                .Build();

            Assert.That(Classify(torrent), Is.EqualTo(((string?)null, (string?)null)));
        }

        [Test]
        public void Classify_LabelAndOpposingName_LabelWins_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Severance.S02E03.1080p.WEB-DL")
                .WithLabels("movies")
                .WithFile("Severance.S02E03.1080p.WEB-DL.mkv", 2800 * TorrentBuilder.MiB)
                .Build();

            Assert.That(Classify(torrent), Is.EqualTo(("Movies", "Label movies")));
        }

        [TestCase("series", "TV Shows", "Label series")]
        [TestCase("Movies", "Movies", "Label movies")]
        [TestCase("music", "Music", "Label music")]
        [TestCase("books", "Books", "Label books")]
        public void Classify_EachLabel_ReturnsItsCategory_Test(string label, string category, string rule) {
            TorrentDto torrent = TorrentBuilder.Create("Unknown.Stuff")
                .WithLabels(label)
                .WithFile("Unknown.Stuff/data.bin", TorrentBuilder.GiB)
                .Build();

            Assert.That(Classify(torrent), Is.EqualTo((category, rule)));
        }
    }
}
