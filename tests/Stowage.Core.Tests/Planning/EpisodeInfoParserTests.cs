using Stowage.Core.Planning;

namespace Stowage.Core.Tests.Planning {
    [TestFixture]
    public class EpisodeInfoParserTests {
        [TestCase("Show.S01E02", "Show", 1)]
        [TestCase("Show.S01E01E02", "Show", 1)]
        [TestCase("Show.S01.E02", "Show", 1)]
        [TestCase("Show.S01", "Show", 1)]
        [TestCase("Show Season 2", "Show", 2)]
        [TestCase("Show.Season.2.1080p", "Show", 2)]
        [TestCase("Шоу Сезон 3", "Шоу", 3)]
        [TestCase("Show 1x05", "Show", 1)]
        [TestCase("Show.12x105.HDTV", "Show", 12)]
        [TestCase("Severance.S02E03.1080p.WEB-DL.mkv", "Severance", 2)]
        [TestCase("The_Mandalorian_-_S03E01", "The Mandalorian", 3)]
        [TestCase("The.Last.of.Us.s01e09.2160p", "The Last of Us", 1)]
        [TestCase("S01E01.mkv", "", 1)]
        [TestCase("[1971 - 1972] Сезон 01 (Season 01)", "", 1)]
        [TestCase("[1971 – 1972] Season 01", "", 1)]
        [TestCase("[1988] Season 08", "", 8)]
        [TestCase("(2019 - ) The.Mandalorian.S03E01", "The Mandalorian", 3)]
        [TestCase("The.Office.(2005).S01E01", "The Office (2005)", 1)]
        [TestCase("[1971-72] Season 01", "", 1)]
        [TestCase("1971-1972 Season 01", "", 1)]
        [TestCase("Columbo (1971 - 1972) Season 01", "Columbo", 1)]
        [TestCase("Columbo.1971-1978.S02E01", "Columbo", 2)]
        [TestCase("The.Daily.Show.2024-05-12.S29E50", "The Daily Show 2024-05-12", 29)]
        [TestCase("Columbo.S01-S10.1080p", "Columbo", null)]
        [TestCase("Columbo [S01-S10]", "Columbo", null)]
        [TestCase("Коломбо (Сезон 1)", "Коломбо", 1)]
        [TestCase("S01-S10", "", null)]
        [TestCase("Bleach S01 - 05", "Bleach", 1)]
        [TestCase("Columbo.S01E01-E02", "Columbo", 1)]
        [TestCase("1923.S01E01", "1923", 1)]
        [TestCase("[REC].S01E01", "[REC]", 1)]
        public void Parse_EpisodeMarker_ReturnsTitleAndSeason_Test(string text, string title, int? season) {
            Assert.That(EpisodeInfoParser.Parse(text), Is.EqualTo(new EpisodeInfo(title, season)));
        }

        [TestCase("Sicario.2015.1080p")]
        [TestCase("S1mple.Movie")]
        [TestCase("Mass.Effect")]
        [TestCase("Movie.1920x1080.mkv")]
        [TestCase("Dune.2021.2160p.UHD.BluRay")]
        public void Parse_NoEpisodeMarker_ReturnsNull_Test(string text) {
            Assert.That(EpisodeInfoParser.Parse(text), Is.Null);
        }
    }
}
