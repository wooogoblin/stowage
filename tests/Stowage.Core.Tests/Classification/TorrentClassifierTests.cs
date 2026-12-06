using Microsoft.Extensions.Logging.Abstractions;
using Stowage.Core.Classification;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Core.Tests.Classification {
    [TestFixture]
    public class TorrentClassifierTests {
        static readonly Guid SeriesId = new("11111111-1111-1111-1111-111111111111");
        static readonly Guid MoviesId = new("22222222-2222-2222-2222-222222222222");

        readonly TorrentClassifier classifier = new(NullLogger<TorrentClassifier>.Instance);

        static ClassificationRule Rule(
            string name,
            Guid categoryId,
            bool enabled = true,
            string[]? labels = null,
            string trackerDomain = "",
            string namePattern = "",
            string[]? extensions = null,
            int share = 0,
            int? maxMatchingFiles = null) {
            return new ClassificationRule(
                Guid.NewGuid(),
                name,
                enabled,
                categoryId,
                labels ?? [],
                trackerDomain,
                namePattern,
                extensions ?? [],
                share,
                maxMatchingFiles);
        }

        static TorrentBuilder Episode() {
            return TorrentBuilder.Create("Severance.S02E03.1080p.WEB-DL")
                .WithFile("Severance.S02E03.1080p.WEB-DL.mkv", 2 * TorrentBuilder.GiB);
        }

        [Test]
        public void Classify_NoRules_ReturnsNotClassified_Test() {
            ClassificationResult result = classifier.Classify(Episode().Build(), []);

            Assert.That(result, Is.EqualTo(new ClassificationResult(null, null, new LocalizedText(TextCodes.NoRuleMatched))));
        }

        [Test]
        public void Classify_LabelMatches_ReturnsRuleCategory_Test() {
            TorrentDto torrent = Episode().WithLabels("tv", "Series").Build();

            ClassificationResult result = classifier.Classify(torrent, [Rule("Label series", SeriesId, labels: ["series"])]);

            Assert.That(result, Is.EqualTo(new ClassificationResult(SeriesId, "Label series", new LocalizedText(TextCodes.RuleMatched, ("rule", "Label series")))));
        }

        [Test]
        public void Classify_LabelDoesNotMatch_ReturnsNotClassified_Test() {
            TorrentDto torrent = Episode().WithLabels("tv").Build();

            ClassificationResult result = classifier.Classify(torrent, [Rule("Label series", SeriesId, labels: ["series"])]);

            Assert.That(result, Is.EqualTo(new ClassificationResult(null, null, new LocalizedText(TextCodes.NoRuleMatched))));
        }

        [TestCase("tracker.example.org", "example.org", true)]
        [TestCase("example.org", "example.org", true)]
        [TestCase("TRACKER.Example.ORG", "example.org", true)]
        [TestCase("notexample.org", "example.org", false)]
        [TestCase("example.org.evil.com", "example.org", false)]
        [TestCase("example.com", "example.org", false)]
        public void Classify_TrackerDomain_MatchesEqualOrSubdomain_Test(string host, string domain, bool expected) {
            TorrentDto torrent = Episode().WithTrackers("other.net", host).Build();

            ClassificationResult result = classifier.Classify(torrent, [Rule("Tracker", SeriesId, trackerDomain: domain)]);

            Assert.That(result.CategoryId, Is.EqualTo(expected ? SeriesId : null));
        }

        [Test]
        public void Classify_SeveralRulesMatch_ReturnsFirst_Test() {
            TorrentDto torrent = Episode().WithLabels("series", "movies").Build();

            ClassificationResult result = classifier.Classify(
                torrent,
                [Rule("Label series", SeriesId, labels: ["series"]), Rule("Label movies", MoviesId, labels: ["movies"])]);

            Assert.That(result, Is.EqualTo(new ClassificationResult(SeriesId, "Label series", new LocalizedText(TextCodes.RuleMatched, ("rule", "Label series")))));
        }

        [Test]
        public void Classify_DisabledRuleMatches_SkipsIt_Test() {
            TorrentDto torrent = Episode().WithLabels("series", "movies").Build();

            ClassificationResult result = classifier.Classify(
                torrent,
                [
                    Rule("Label series", SeriesId, enabled: false, labels: ["series"]),
                    Rule("Label movies", MoviesId, labels: ["movies"])
                ]);

            Assert.That(result, Is.EqualTo(new ClassificationResult(MoviesId, "Label movies", new LocalizedText(TextCodes.RuleMatched, ("rule", "Label movies")))));
        }

        [Test]
        public void Classify_RuleWithoutConditions_MatchesAnyTorrent_Test() {
            ClassificationResult result = classifier.Classify(Episode().Build(), [Rule("Catch-all", MoviesId)]);

            Assert.That(result, Is.EqualTo(new ClassificationResult(MoviesId, "Catch-all", new LocalizedText(TextCodes.RuleMatched, ("rule", "Catch-all")))));
        }

        [Test]
        public void Classify_NamePatternMatchesTorrentName_ReturnsRule_Test() {
            ClassificationResult result = classifier.Classify(
                Episode().Build(),
                [Rule("Season", SeriesId, namePattern: @"s\d{2}e\d{2}")]);

            Assert.That(result.CategoryId, Is.EqualTo(SeriesId));
        }

        [Test]
        public void Classify_NamePatternMatchesWantedFilePath_ReturnsRule_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Dune.2021.BluRay")
                .WithFile("Dune.2021.BluRay/BDMV/STREAM/00000.m2ts", 30 * TorrentBuilder.GiB)
                .Build();

            ClassificationResult result = classifier.Classify(torrent, [Rule("Blu-ray", MoviesId, namePattern: "(^|/)BDMV/STREAM/")]);

            Assert.That(result.CategoryId, Is.EqualTo(MoviesId));
        }

        [Test]
        public void Classify_NamePatternMatchesOnlyUnwantedFilePath_ReturnsNotClassified_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Dune.2021.BluRay")
                .WithFile("Dune.2021.BluRay/Dune.2021.mkv", 10 * TorrentBuilder.GiB)
                .WithFile("Dune.2021.BluRay/BDMV/STREAM/00000.m2ts", 30 * TorrentBuilder.GiB, wanted: false)
                .Build();

            ClassificationResult result = classifier.Classify(torrent, [Rule("Blu-ray", MoviesId, namePattern: "(^|/)BDMV/STREAM/")]);

            Assert.That(result.CategoryId, Is.Null);
        }

        [Test]
        public void Classify_NamePatternIsCaseInsensitive_ReturnsRule_Test() {
            ClassificationResult result = classifier.Classify(Episode().Build(), [Rule("Season", SeriesId, namePattern: "SEVERANCE")]);

            Assert.That(result.CategoryId, Is.EqualTo(SeriesId));
        }

        [Test]
        public void Classify_NamePatternTimesOut_RuleDoesNotMatchAndNextRuleIsUsed_Test() {
            TorrentDto torrent = TorrentBuilder.Create(new string('a', 40) + "!")
                .WithLabels("movies")
                .WithFile("movie.mkv", TorrentBuilder.GiB)
                .Build();

            ClassificationResult result = classifier.Classify(
                torrent,
                [Rule("Catastrophic backtracking", SeriesId, namePattern: "(a+)+$"), Rule("Label movies", MoviesId, labels: ["movies"])]);

            Assert.That(result, Is.EqualTo(new ClassificationResult(MoviesId, "Label movies", new LocalizedText(TextCodes.RuleMatched, ("rule", "Label movies")))));
        }

        [TestCase(900, 100, true)]
        [TestCase(800, 200, true)]
        [TestCase(700, 300, false)]
        public void Classify_ExtensionShare_RequiresMinimumShareOfSize_Test(int videoMiB, int otherMiB, bool expected) {
            TorrentDto torrent = TorrentBuilder.Create("Mixed.Pack")
                .WithFile("Mixed.Pack/video.mkv", videoMiB * TorrentBuilder.MiB)
                .WithFile("Mixed.Pack/book.pdf", otherMiB * TorrentBuilder.MiB)
                .Build();

            ClassificationResult result = classifier.Classify(
                torrent,
                [Rule("Video", MoviesId, extensions: ["mkv", "mp4"], share: 80)]);

            Assert.That(result.CategoryId, Is.EqualTo(expected ? MoviesId : null));
        }

        [Test]
        public void Classify_ExtensionShare_IgnoresUnwantedFiles_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Mixed.Pack")
                .WithFile("Mixed.Pack/video.mkv", 900 * TorrentBuilder.MiB)
                .WithFile("Mixed.Pack/book.pdf", 900 * TorrentBuilder.MiB, wanted: false)
                .Build();

            ClassificationResult result = classifier.Classify(
                torrent,
                [Rule("Video", MoviesId, extensions: ["mkv"], share: 80)]);

            Assert.That(result.CategoryId, Is.EqualTo(MoviesId));
        }

        [Test]
        public void Classify_ExtensionComparison_IgnoresCase_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Pack").WithFile("Pack/VIDEO.MKV", TorrentBuilder.GiB).Build();

            ClassificationResult result = classifier.Classify(torrent, [Rule("Video", MoviesId, extensions: ["mkv"], share: 80)]);

            Assert.That(result.CategoryId, Is.EqualTo(MoviesId));
        }

        [Test]
        public void Classify_MaxMatchingFilesNotExceededIgnoringExtras_ReturnsRule_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Sicario.2015.1080p.BluRay")
                .WithFile("Sicario.2015.1080p.BluRay/Sicario.2015.1080p.BluRay.mkv", 12 * TorrentBuilder.GiB)
                .WithFile("Sicario.2015.1080p.BluRay/Sample/sample.mkv", 50 * TorrentBuilder.MiB)
                .Build();

            ClassificationResult result = classifier.Classify(
                torrent,
                [Rule("Single file", MoviesId, extensions: ["mkv"], share: 80, maxMatchingFiles: 1)]);

            Assert.That(result.CategoryId, Is.EqualTo(MoviesId));
        }

        [Test]
        public void Classify_MaxMatchingFilesExceeded_ReturnsNotClassified_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Severance.S02.1080p")
                .WithFile("Severance.S02.1080p/Severance.S02E01.mkv", 2 * TorrentBuilder.GiB)
                .WithFile("Severance.S02.1080p/Severance.S02E02.mkv", 2 * TorrentBuilder.GiB)
                .Build();

            ClassificationResult result = classifier.Classify(
                torrent,
                [Rule("Single file", MoviesId, extensions: ["mkv"], share: 80, maxMatchingFiles: 1)]);

            Assert.That(result.CategoryId, Is.Null);
        }

        [Test]
        public void Classify_AllConditionsRequired_LabelMatchesButExtensionsDoNot_UsesNextRule_Test() {
            TorrentDto torrent = Episode().WithLabels("series").Build();

            ClassificationResult result = classifier.Classify(
                torrent,
                [
                    Rule("Series from books", SeriesId, labels: ["series"], extensions: ["pdf"], share: 80),
                    Rule("Label series", MoviesId, labels: ["series"])
                ]);

            Assert.That(result, Is.EqualTo(new ClassificationResult(MoviesId, "Label series", new LocalizedText(TextCodes.RuleMatched, ("rule", "Label series")))));
        }
    }
}
