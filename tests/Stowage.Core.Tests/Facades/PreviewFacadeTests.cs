using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Stowage.Core.Classification;
using Stowage.Core.Facades;
using Stowage.Core.Facades.Models;
using Stowage.Core.Placements;
using Stowage.Core.Planning;
using Stowage.Core.Settings;
using Stowage.Core.Tests.Fakes;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;
using Stowage.Core.Validation;

namespace Stowage.Core.Tests.Facades {
    [TestFixture]
    public class PreviewFacadeTests {
        const string EpisodeName = "Severance.S02E03.1080p.WEB-DL.mkv";
        const long Length = 2 * TorrentBuilder.GiB;

        InMemoryPlacementRepository placements = null!;
        InMemorySettingsRepository settingsRepository = null!;
        Mock<ITransmissionClient> transmission = null!;
        List<TorrentDto> torrents = null!;
        PreviewFacade facade = null!;
        Guid seriesId;
        Guid moviesId;

        [SetUp]
        public void SetUp() {
            StowageSettings settings = TestSettings.Create(ProcessingMode.Approval);
            seriesId = TestSettings.Category(settings, "TV Shows").Id;
            moviesId = TestSettings.Category(settings, "Movies").Id;
            placements = new InMemoryPlacementRepository();
            settingsRepository = new InMemorySettingsRepository(settings);
            torrents = [];
            transmission = new Mock<ITransmissionClient>();
            transmission
                .Setup(t => t.GetTorrentsAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(() => new TorrentSnapshot(torrents.ToList(), []));
            TorrentClassifier classifier = new(NullLogger<TorrentClassifier>.Instance);
            facade = new PreviewFacade(
                settingsRepository,
                placements,
                transmission.Object,
                classifier,
                new PlacementPlanner(classifier));
        }

        static TorrentDto Episode() {
            return TorrentBuilder.Create(EpisodeName).WithFile(EpisodeName, Length).Build();
        }

        static TorrentDto Documentary() {
            return TorrentBuilder.Create("Documentary.Collection")
                .WithHash("8b7a6c5d4e3f20191817161514131211100f0e0d")
                .WithFile("Documentary.Collection/Part1.mkv", 3 * TorrentBuilder.GiB)
                .WithFile("Documentary.Collection/Part2.mkv", 3 * TorrentBuilder.GiB)
                .Build();
        }

        Placement AddPlacement(TorrentDto torrent, Guid? manualCategoryId = null) {
            Placement placement = new() {
                Id = Guid.NewGuid(),
                TorrentHash = torrent.Hash,
                TorrentAddedAt = torrent.AddedAt,
                TorrentName = torrent.Name,
                ManualCategoryId = manualCategoryId
            };
            placements.Items.Add(placement);
            return placement;
        }

        void VerifyTorrentsRequestedWithSavedConnection() {
            transmission.Verify(
                t => t.GetTorrentsAsync(
                    It.Is<TransmissionConnection>(c => c == settingsRepository.Current.Transmission),
                    It.IsAny<CancellationToken>()),
                Times.Once);
        }

        static ClassificationRule NameRule(string name, string pattern, Guid categoryId) {
            return new ClassificationRule(Guid.NewGuid(), name, true, categoryId, [], "", pattern, [], 0, null);
        }

        [Test]
        public async Task PreviewAsync_FileNameWithCategory_PlansHypotheticalFile_Test() {
            PreviewRequest request = new(null, EpisodeName, seriesId, null, null);

            PreviewResultDto result = await facade.PreviewAsync(request, CancellationToken.None);

            Assert.That(result.Classification, Is.EqualTo(new ClassificationResult(seriesId, null, new LocalizedText(TextCodes.CategoryChosenManually))));
            Assert.That(result.Plan, Is.Not.Null);
            Assert.That(result.Plan!.CategoryId, Is.EqualTo(seriesId));
            Assert.That(result.Plan.DestinationRoot, Is.EqualTo("VIDEO/Series"));
            Assert.That(
                result.Plan.Files,
                Is.EqualTo(new[] {
                    new PlannedFile(
                        "VIDEO/Downloads/" + EpisodeName,
                        "VIDEO/Series/Severance/Season 02/" + EpisodeName,
                        FileAction.Hardlink,
                        TorrentBuilder.GiB)
                }));
            Assert.That(result.Plan.SkippedFiles, Is.Empty);
            Assert.That(result.Plan.CoversAllFiles, Is.True);
            Assert.That(result.Plan.Error, Is.Null);
            transmission.Verify(t => t.GetTorrentsAsync(It.IsAny<TransmissionConnection>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Test]
        public async Task PreviewAsync_FileNameWithoutCategory_ClassifiesByDefaultRules_Test() {
            PreviewRequest request = new(null, "Severance.S02E03.1080p.mkv", null, null, null);

            PreviewResultDto result = await facade.PreviewAsync(request, CancellationToken.None);

            Assert.That(
                result.Classification,
                Is.EqualTo(new ClassificationResult(seriesId, "TV episode by season number", new LocalizedText(TextCodes.RuleMatched, ("rule", "TV episode by season number")))));
            Assert.That(result.Plan!.Files.Single().Destination, Is.EqualTo("VIDEO/Series/Severance/Season 02/Severance.S02E03.1080p.mkv"));
        }

        [Test]
        public async Task PreviewAsync_FileNameWithDraftRules_ClassifiesByDraft_Test() {
            ClassificationRule rule = NameRule("Episodes by number", @"S\d{2}E\d{2}", seriesId);
            PreviewRequest request = new(null, EpisodeName, null, null, [rule]);

            PreviewResultDto result = await facade.PreviewAsync(request, CancellationToken.None);

            Assert.That(result.Classification, Is.EqualTo(new ClassificationResult(seriesId, "Episodes by number", new LocalizedText(TextCodes.RuleMatched, ("rule", "Episodes by number")))));
            Assert.That(result.Plan!.Files.Single().Destination, Is.EqualTo("VIDEO/Series/Severance/Season 02/" + EpisodeName));
        }

        [Test]
        public async Task PreviewAsync_DraftCategoryWithSavedId_ReplacesSavedCategory_Test() {
            Category draft = TestSettings.Category(settingsRepository.Current, "TV Shows") with { Destination = "VIDEO/TV" };
            PreviewRequest request = new(null, EpisodeName, seriesId, draft, null);

            PreviewResultDto result = await facade.PreviewAsync(request, CancellationToken.None);

            Assert.That(result.Plan!.DestinationRoot, Is.EqualTo("VIDEO/TV"));
            Assert.That(result.Plan.Files.Single().Destination, Is.EqualTo("VIDEO/TV/Severance/Season 02/" + EpisodeName));
            Assert.That(TestSettings.Category(settingsRepository.Current, "TV Shows").Destination, Is.EqualTo("VIDEO/Series"));
        }

        [Test]
        public async Task PreviewAsync_DraftCategoryWithNewId_IsAddedToSavedCategories_Test() {
            Guid draftId = new("c3d4e5f6-0718-4293-a4b5-c6d7e8f90a1b");
            Category draft = new(
                draftId,
                "Documentaries",
                "VIDEO/Docs",
                CategoryLayout.Flatten,
                "",
                "",
                false,
                false,
                NameMismatchPolicy.Skip,
                FileAction.Copy,
                CollisionPolicy.AddSuffix,
                [],
                false,
                0,
                null);
            PreviewRequest request = new(null, EpisodeName, draftId, draft, null);

            PreviewResultDto result = await facade.PreviewAsync(request, CancellationToken.None);

            Assert.That(result.Classification, Is.EqualTo(new ClassificationResult(draftId, null, new LocalizedText(TextCodes.CategoryChosenManually))));
            Assert.That(
                result.Plan!.Files,
                Is.EqualTo(new[] { new PlannedFile("VIDEO/Downloads/" + EpisodeName, "VIDEO/Docs/" + EpisodeName, FileAction.Copy, TorrentBuilder.GiB) }));
        }

        [Test]
        public void PreviewAsync_InvalidDraftCategory_ThrowsValidationErrors_Test() {
            Category draft = TestSettings.Category(settingsRepository.Current, "Movies") with { Id = Guid.NewGuid(), Name = "" };
            PreviewRequest request = new(null, EpisodeName, null, draft, null);

            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.PreviewAsync(request, CancellationToken.None));

            Assert.That(exception!.Errors, Is.EqualTo(new[] { new ValidationError("categories[4].name", new LocalizedText(TextCodes.CategoryNameRequired)) }));
        }

        [Test]
        public void PreviewAsync_InvalidDraftRules_ThrowsValidationErrors_Test() {
            ClassificationRule broken = NameRule("Broken", "[", seriesId);
            PreviewRequest request = new(null, EpisodeName, null, null, [broken]);

            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.PreviewAsync(request, CancellationToken.None));

            Assert.That(
                exception!.Errors,
                Is.EqualTo(new[] {
                    new ValidationError("rules[0].namePattern", new LocalizedText(TextCodes.RulePatternInvalid))
                }));
        }

        [Test]
        public void PreviewAsync_UnknownCategory_ThrowsValidationError_Test() {
            PreviewRequest request = new(null, EpisodeName, Guid.NewGuid(), null, null);

            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.PreviewAsync(request, CancellationToken.None));

            Assert.That(exception!.Errors, Is.EqualTo(new[] { new ValidationError("categoryId", new LocalizedText(TextCodes.CategoryNotFound)) }));
        }

        [Test]
        public void PreviewAsync_NoPlacementAndNoFileName_ThrowsValidationError_Test() {
            PreviewRequest request = new(null, "  ", null, null, null);

            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.PreviewAsync(request, CancellationToken.None));

            Assert.That(
                exception!.Errors,
                Is.EqualTo(new[] { new ValidationError("fileName", new LocalizedText(TextCodes.NothingToPreview)) }));
        }

        [Test]
        public async Task PreviewAsync_Placement_UsesFreshTorrentFromTransmission_Test() {
            TorrentDto torrent = Episode();
            torrents.Add(torrent);
            Placement placement = AddPlacement(torrent);
            PreviewRequest request = new(placement.Id, null, null, null, null);

            PreviewResultDto result = await facade.PreviewAsync(request, CancellationToken.None);

            VerifyTorrentsRequestedWithSavedConnection();
            Assert.That(
                result.Classification,
                Is.EqualTo(new ClassificationResult(seriesId, "TV episode by season number", new LocalizedText(TextCodes.RuleMatched, ("rule", "TV episode by season number")))));
            Assert.That(
                result.Plan!.Files,
                Is.EqualTo(new[] {
                    new PlannedFile(
                        "VIDEO/Downloads/" + EpisodeName,
                        "VIDEO/Series/Severance/Season 02/" + EpisodeName,
                        FileAction.Hardlink,
                        Length)
                }));
        }

        [Test]
        public async Task PreviewAsync_PlacementWithChosenCategory_PlansWithThatCategory_Test() {
            TorrentDto torrent = Episode();
            torrents.Add(torrent);
            Placement placement = AddPlacement(torrent);
            PreviewRequest request = new(placement.Id, null, moviesId, null, null);

            PreviewResultDto result = await facade.PreviewAsync(request, CancellationToken.None);

            Assert.That(result.Classification, Is.EqualTo(new ClassificationResult(moviesId, null, new LocalizedText(TextCodes.CategoryChosenManually))));
            Assert.That(result.Plan!.Files.Single().Destination, Is.EqualTo("VIDEO/Movies/" + EpisodeName));
        }

        [Test]
        public async Task PreviewAsync_PlacementWithManualCategory_KeepsManualCategory_Test() {
            TorrentDto torrent = Episode();
            torrents.Add(torrent);
            Placement placement = AddPlacement(torrent, moviesId);
            PreviewRequest request = new(placement.Id, null, null, null, null);

            PreviewResultDto result = await facade.PreviewAsync(request, CancellationToken.None);

            Assert.That(result.Classification.CategoryId, Is.EqualTo(moviesId));
        }

        [Test]
        public void PreviewAsync_UnknownPlacement_ThrowsValidationError_Test() {
            PreviewRequest request = new(Guid.NewGuid(), null, null, null, null);

            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.PreviewAsync(request, CancellationToken.None));

            Assert.That(exception!.Errors, Is.EqualTo(new[] { new ValidationError("placementId", new LocalizedText(TextCodes.PlacementNotFound)) }));
        }

        [Test]
        public void PreviewAsync_TorrentGoneFromTransmission_ThrowsValidationError_Test() {
            Placement placement = AddPlacement(Episode());
            PreviewRequest request = new(placement.Id, null, null, null, null);

            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.PreviewAsync(request, CancellationToken.None));

            Assert.That(
                exception!.Errors,
                Is.EqualTo(new[] { new ValidationError("placementId", new LocalizedText(TextCodes.TorrentGone)) }));
        }

        [Test]
        public async Task PreviewRulesAsync_DraftRules_ComparesWithSavedRulesForCompleteTorrents_Test() {
            TorrentDto downloading = TorrentBuilder.Create("Dune.Part.Two.2024.2160p.WEB-DL.mkv")
                .WithHash("1111111111111111111111111111111111111111")
                .WithStatus(TorrentStatus.Downloading)
                .WithPercentDone(0.5)
                .WithFile("Dune.Part.Two.2024.2160p.WEB-DL.mkv", 40 * TorrentBuilder.GiB, bytesCompleted: 20 * TorrentBuilder.GiB)
                .Build();
            torrents.AddRange([Episode(), Documentary(), downloading]);
            ClassificationRule draft = NameRule("Documentaries to Movies", "Documentary", moviesId);

            IReadOnlyList<RulePreviewDto> previews = await facade.PreviewRulesAsync([draft], CancellationToken.None);

            VerifyTorrentsRequestedWithSavedConnection();
            Assert.That(
                previews,
                Is.EqualTo(new[] {
                    new RulePreviewDto(EpisodeName, seriesId, "TV episode by season number", null, null),
                    new RulePreviewDto("Documentary.Collection", null, null, moviesId, "Documentaries to Movies")
                }));
        }

        [Test]
        public void PreviewRulesAsync_InvalidDraftRules_ThrowsValidationErrors_Test() {
            ClassificationRule broken = NameRule("Broken", "[", seriesId);

            StowageValidationException? exception = Assert.ThrowsAsync<StowageValidationException>(
                () => facade.PreviewRulesAsync([broken], CancellationToken.None));

            Assert.That(exception!.Errors.Select(e => e.Field), Is.EqualTo(new[] { "rules[0].namePattern" }));
        }

        [Test]
        public async Task PlanAllAsync_Torrents_PlansOnlyCompleteOnesWithoutWriting_Test() {
            TorrentDto downloading = TorrentBuilder.Create("Dune.Part.Two.2024.2160p.WEB-DL.mkv")
                .WithHash("1111111111111111111111111111111111111111")
                .WithStatus(TorrentStatus.Downloading)
                .WithPercentDone(0.5)
                .WithFile("Dune.Part.Two.2024.2160p.WEB-DL.mkv", 40 * TorrentBuilder.GiB, bytesCompleted: 20 * TorrentBuilder.GiB)
                .Build();
            torrents.AddRange([Episode(), Documentary(), downloading]);

            IReadOnlyList<TorrentPlanDto> plans = await facade.PlanAllAsync(CancellationToken.None);

            VerifyTorrentsRequestedWithSavedConnection();
            Assert.That(plans.Select(p => (p.TorrentName, p.CategoryName)), Is.EqualTo(new (string, string?)[] {
                (EpisodeName, "TV Shows"),
                ("Documentary.Collection", null)
            }));
            Assert.That(plans[0].Preview.Plan!.Files.Single().Destination, Is.EqualTo("VIDEO/Series/Severance/Season 02/" + EpisodeName));
            Assert.That(plans[1].Preview.Plan, Is.Null);
            Assert.That(plans[1].Preview.Classification, Is.EqualTo(new ClassificationResult(null, null, new LocalizedText(TextCodes.NoRuleMatched))));
            Assert.That(placements.Items, Is.Empty);
            Assert.That(settingsRepository.Current.Revision, Is.EqualTo(0));
        }
    }
}
