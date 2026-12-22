using Stowage.Core.Planning;
using Stowage.Core.Settings;
using Stowage.Core.Texts;

namespace Stowage.Core.Tests.Planning {
    [TestFixture]
    public class PathTemplateRendererTests {
        static readonly Category Series = DefaultSettingsBuilder.Build().Categories.Single(c => c.Name == "TV Shows");
        static readonly Category Music = DefaultSettingsBuilder.Build().Categories.Single(c => c.Name == "Music");

        static Category WithTemplate(string template) {
            return Series with { Template = template };
        }

        [Test]
        public void Render_EpisodeInFileName_UsesFileNameEpisode_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                Series,
                "Severance.1080p.WEB-DL",
                "Severance.1080p.WEB-DL/Severance.S02E03.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("Severance/Season 02", null)));
        }

        [Test]
        public void Render_EpisodeInFileNameAndName_PrefersFileName_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                Series,
                "Severance.S01.1080p",
                "Severance.S01.1080p/Severance.S02E03.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("Severance/Season 02", null)));
        }

        [Test]
        public void Render_EpisodeInDirectory_UsesDirectoryEpisode_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                Series,
                "Severance.Complete.Collection",
                "Severance.Complete.Collection/Severance.S02/part3.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("Severance/Season 02", null)));
        }

        [Test]
        public void Render_EpisodeInNearestDirectory_PrefersNearestDirectory_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                Series,
                "Show.S01",
                "Show.S01/Show.S03/part.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("Show/Season 03", null)));
        }

        [Test]
        public void Render_EpisodeOnlyInTorrentName_UsesTorrentName_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(Series, "Fallout.Season.2.2160p", "episode04.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("Fallout/Season 02", null)));
        }

        [Test]
        public void Render_DirectoryWithoutTitle_UsesTorrentNameAsTitle_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                Series,
                "Fallout.Complete",
                "Fallout.Complete/Season 2/e04.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("Fallout.Complete/Season 02", null)));
        }

        [TestCase("[1971 - 1972] Season 01", "Columbo/Season 01")]
        [TestCase("[1972 - 1973] Season 02", "Columbo/Season 02")]
        public void Render_YearsBeforeSeasonInDirectory_UsesTorrentNameWithoutYears_Test(string directory, string path) {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                Series,
                "[1968 - 1972] Columbo",
                "[1968 - 1972] Columbo/" + directory + "/01 Murder by the Book.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult(path, null)));
        }

        [Test]
        public void Render_TorrentNameWithOnlyYears_KeepsTorrentNameAsTitle_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(Series, "[1971]", "[1971]/Season 1/01.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("[1971]/Season 01", null)));
        }

        [TestCase("[1923] S01 1080p", "01.mkv", "[1923] S01 1080p/Season 01")]
        [TestCase("[1971 - 1972] Season 01 (1080p)", "01.mkv", "[1971 - 1972] Season 01 (1080p)/Season 01")]
        [TestCase("S01-S10", "S02E01.mkv", "S01-S10/Season 02")]
        public void Render_TorrentNameWithoutTitle_UsesWholeName_Test(string torrent, string file, string path) {
            TemplateRenderResult result = PathTemplateRenderer.Render(Series, torrent, torrent + "/" + file);

            Assert.That(result, Is.EqualTo(new TemplateRenderResult(path, null)));
        }

        [TestCase("Columbo.S01-S10.1080p", "Columbo")]
        [TestCase("Columbo (1968-1978) 1080p", "Columbo 1080p")]
        [TestCase("Columbo.S01/S01-S02", "Columbo")]
        [TestCase("Columbo (Seasons 1-10) 1080p", "Columbo (Seasons 1-10) 1080p")]
        public void Render_FolderWithoutSeasonInPack_ReturnsShowFolder_Test(string folder, string showFolder) {
            TemplateRenderResult result = PathTemplateRenderer.Render(Series, folder.Split('/')[0], folder + "/Pilots/01 Prescription Murder.mkv");

            Assert.That(result.Path, Is.Null);
            Assert.That(result.ShowFolder, Is.EqualTo(showFolder));
        }

        [Test]
        public void Render_SeasonWithoutPadding_ReturnsPlainNumber_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                WithTemplate("{title}/S{season}"),
                "Show.S03E01",
                "Show.S03E01.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("Show/S3", null)));
        }

        [Test]
        public void Render_NameToken_ReplacesSeparatorsInValue_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(WithTemplate("{name}"), "AC/DC: Live\\1991", "AC_DC.flac");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("AC_DC_ Live_1991", null)));
        }

        [Test]
        public void Render_NoSeasonButTemplateNeedsIt_ReturnsNoValueError_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                Series,
                "Sicario.2015.1080p",
                "Sicario.2015.1080p/Sicario.2015.1080p.mkv");

            Assert.That(
                result,
                Is.EqualTo(new TemplateRenderResult(
                    null,
                    new LocalizedText(TextCodes.TokenNoValue, ("name", "Sicario.2015.1080p/Sicario.2015.1080p.mkv"), ("token", "{season}"))) {
                    ShowFolder = "Sicario.2015.1080p"
                }));
        }

        [TestCase("{title}/Season {season:00}", "Columbo")]
        [TestCase("Shows/{title}/Season {season:00}", "Shows/Columbo")]
        [TestCase("{title} - Season {season:00}", null)]
        [TestCase("Shows/{title} - Season {season:00}", null)]
        [TestCase("Season {season:00}/{title}", null)]
        [TestCase("Shows/{season:00}/{title}", null)]
        [TestCase("{title}/{year}", null)]
        public void Render_NoSeason_ReturnsShowFolderOnlyWhenTitleIsParentFolder_Test(string template, string? showFolder) {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                WithTemplate(template),
                "[1968 - 1972] Columbo",
                "[1968 - 1972] Columbo/[1968 - 1971] Pilots/01 Prescription Murder.mkv");

            Assert.That(result.Path, Is.Null);
            Assert.That(result.ShowFolder, Is.EqualTo(showFolder));
        }

        [Test]
        public void Render_NoSeasonAndTemplateWithoutSeason_ReturnsPath_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                WithTemplate("{name}"),
                "Sicario.2015.1080p",
                "Sicario.2015.1080p/a.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("Sicario.2015.1080p", null)));
        }

        [Test]
        public void Render_TokenInTorrentName_IsNotReplacedTwice_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(WithTemplate("{name}"), "{season}.S01", "a.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("{season}.S01", null)));
        }

        [Test]
        public void Render_FileWithoutTitle_TakesTitleFromDirectory_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                Series,
                "Severance.S02.1080p.WEB-DL",
                "Severance.S02.1080p.WEB-DL/S02E01.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("Severance/Season 02", null)));
        }

        [Test]
        public void Render_FileWithoutTitle_SeasonFromFileAndTitleFromDirectory_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                Series,
                "Complete.Collection",
                "Complete.Collection/Show.S01/S03E01.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("Show/Season 03", null)));
        }

        [Test]
        public void Render_FileWithoutTitleAndNoTitleAnywhere_UsesTorrentName_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                Series,
                "Complete.Collection",
                "Complete.Collection/S03E01.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("Complete.Collection/Season 03", null)));
        }

        [Test]
        public void Render_NamePatternGroups_BecomeTokensFromTorrentName_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                Music,
                "Pink Floyd - The Wall (1979) [FLAC]",
                "Pink Floyd - The Wall (1979) [FLAC]/CD1/01.In the Flesh.flac");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("Pink Floyd/1979 - The Wall", null)));
        }

        [Test]
        public void Render_NamePatternIsCaseInsensitive_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                Music with { NamePattern = @"^(?<artist>.+?) - (?<album>.+?) \((?<year>[0-9]{4})\) \[flac\]" },
                "PINK FLOYD - THE WALL (1979) [FLAC]",
                "01.flac");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("PINK FLOYD/1979 - THE WALL", null)));
        }

        [Test]
        public void Render_MatchEachFile_ParsesPathOfEveryFile_Test() {
            Category category = Series with {
                Template = "{show}/Season {season:00}",
                NamePattern = @"^(?<show>[^/]+)/Season (?<season>[0-9]+)/",
                MatchEachFile = true
            };

            TemplateRenderResult first = PathTemplateRenderer.Render(category, "Severance Pack", "Severance Pack/Season 1/E01.mkv");
            TemplateRenderResult second = PathTemplateRenderer.Render(category, "Severance Pack", "Severance Pack/Season 2/E01.mkv");

            Assert.That(first, Is.EqualTo(new TemplateRenderResult("Severance Pack/Season 01", null)));
            Assert.That(second, Is.EqualTo(new TemplateRenderResult("Severance Pack/Season 02", null)));
        }

        [Test]
        public void Render_MatchEachFileDisabled_ParsesTorrentNameNotPath_Test() {
            Category category = Series with {
                Template = "{show}",
                NamePattern = @"^(?<show>[^/]+)/Season",
                MatchEachFile = false
            };

            TemplateRenderResult result = PathTemplateRenderer.Render(category, "Severance Pack", "Severance Pack/Season 1/E01.mkv");

            Assert.That(
                result,
                Is.EqualTo(new TemplateRenderResult(
                    null,
                    new LocalizedText(TextCodes.NamePatternMismatch, ("name", "Severance Pack"), ("category", "TV Shows")))));
        }

        [Test]
        public void Render_GroupNamedAsBuiltInToken_OverridesBuiltInToken_Test() {
            Category category = WithTemplate("{title}") with { NamePattern = @"^(?<title>.+?) \(" };

            TemplateRenderResult result = PathTemplateRenderer.Render(category, "Dune (2021)", "Dune (2021)/Dune.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("Dune", null)));
        }

        [Test]
        public void Render_BuiltInTokensWithNamePattern_StayAvailable_Test() {
            Category category = WithTemplate("{name}/{title}") with { NamePattern = @"^(?<year>[0-9]{4})" };

            TemplateRenderResult result = PathTemplateRenderer.Render(category, "1984.Brazil", "1984.Brazil/a.mkv");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("1984.Brazil/1984.Brazil", null)));
        }

        [Test]
        public void Render_NumberFormatOnNumericGroup_PadsToTwoDigits_Test() {
            Category category = WithTemplate("{disc:00}") with { NamePattern = @"CD(?<disc>[0-9]+)" };

            TemplateRenderResult result = PathTemplateRenderer.Render(category, "Pink Floyd - The Wall CD7", "a.flac");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("07", null)));
        }

        [Test]
        public void Render_NumberFormatOnNonNumber_ReturnsError_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                Music with { Template = "{album:00}" },
                "Pink Floyd - The Wall (1979)",
                "a.flac");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult(null, new LocalizedText(TextCodes.TokenNotNumber, ("token", "{album}"), ("value", "The Wall")))));
        }

        [Test]
        public void Render_GroupValue_ReplacesDotsAndUnderscoresWithSpaces_Test() {
            Category category = WithTemplate("{artist}/{album}") with { NamePattern = @"^(?<artist>.+?) - (?<album>.+)$" };

            TemplateRenderResult result = PathTemplateRenderer.Render(category, "Pink.Floyd - The_Wall", "a.flac");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("Pink Floyd/The Wall", null)));
        }

        [Test]
        public void Render_GroupValue_TrimsSpacesAndDashes_Test() {
            Category category = WithTemplate("{album}") with { NamePattern = @"^Artist (?<album>.+)$" };

            TemplateRenderResult result = PathTemplateRenderer.Render(category, "Artist -..The.Wall.- ", "a.flac");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("The Wall", null)));
        }

        [Test]
        public void Render_GroupValueWithSeparators_ReplacesThem_Test() {
            Category category = WithTemplate("{artist}") with { NamePattern = @"^(?<artist>.+?) - " };

            TemplateRenderResult result = PathTemplateRenderer.Render(category, "AC/DC - Live: Paris\\1991 - FLAC", "a.flac");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult("AC_DC", null)));
        }

        [Test]
        public void Render_EmptyOptionalGroup_ReturnsNoValueError_Test() {
            Category category = WithTemplate("{artist}/{year}") with {
                NamePattern = @"^(?<artist>.+?)(?: \((?<year>[0-9]{4})\))?$"
            };

            TemplateRenderResult result = PathTemplateRenderer.Render(category, "Pink Floyd", "Pink Floyd/a.flac");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult(null, new LocalizedText(TextCodes.TokenNoValue, ("name", "Pink Floyd"), ("token", "{year}")))));
        }

        [Test]
        public void Render_UnknownToken_ReturnsNoValueError_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(WithTemplate("{band}"), "Pink Floyd", "a.flac");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult(null, new LocalizedText(TextCodes.TokenNoValue, ("name", "a.flac"), ("token", "{band}")))));
        }

        [Test]
        public void Render_NamePatternDoesNotMatch_ReturnsMismatchError_Test() {
            TemplateRenderResult result = PathTemplateRenderer.Render(
                Music,
                "Artist – 1984 – Album",
                "Artist – 1984 – Album/01.flac");

            Assert.That(
                result,
                Is.EqualTo(new TemplateRenderResult(
                    null,
                    new LocalizedText(TextCodes.NamePatternMismatch, ("name", "Artist – 1984 – Album"), ("category", "Music")))));
        }

        [Test]
        public void Render_CatastrophicNamePattern_ReturnsTimeoutError_Test() {
            Category category = WithTemplate("{name}") with { NamePattern = "^(a+)+$" };

            TemplateRenderResult result = PathTemplateRenderer.Render(category, new string('a', 40) + "!", "a.flac");

            Assert.That(result, Is.EqualTo(new TemplateRenderResult(null, new LocalizedText(TextCodes.NamePatternTimeout))));
        }

        [Test]
        public void BuiltInTokens_AllSupported_Test() {
            Assert.That(PathTemplateRenderer.BuiltInTokens, Is.EqualTo(new[] { "name", "title", "season" }));
        }
    }
}
