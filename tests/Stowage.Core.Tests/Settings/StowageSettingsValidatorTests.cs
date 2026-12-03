using Stowage.Core.Settings;
using Stowage.Core.Texts;

namespace Stowage.Core.Tests.Settings {
    [TestFixture]
    public class StowageSettingsValidatorTests {
        const int SeriesIndex = 0;
        const int ExtensionRuleIndex = 4;
        const int LabelRuleIndex = 0;
        static readonly LocalizedText NotSet = new(TextCodes.ValueNotSet);

        static StowageSettings Base() {
            StowageSettings defaults = DefaultSettingsBuilder.Build() with {
                PathMapping = new PathMapping("/downloads", "VIDEO/Downloads")
            };
            return WithCategory(defaults, SeriesIndex, c => c with { Destination = "VIDEO/TV" });
        }

        static StowageSettings WithCategory(StowageSettings settings, int index, Func<Category, Category> change) {
            return settings with { Categories = settings.Categories.Select((c, i) => i == index ? change(c) : c).ToList() };
        }

        static StowageSettings WithRule(StowageSettings settings, int index, Func<ClassificationRule, ClassificationRule> change) {
            return settings with { Rules = settings.Rules.Select((r, i) => i == index ? change(r) : r).ToList() };
        }

        static void AssertSingleError(StowageSettings settings, string field, LocalizedText text) {
            Assert.That(StowageSettingsValidator.Validate(settings), Is.EqualTo(new[] { new ValidationError(field, text) }));
        }

        static void AssertSingleErrorWithCode(StowageSettings settings, string field, string code) {
            IReadOnlyList<ValidationError> errors = StowageSettingsValidator.Validate(settings);

            Assert.That(errors.Select(e => e.Field), Is.EqualTo(new[] { field }));
            Assert.That(errors[0].Text.Code, Is.EqualTo(code));
        }

        [Test]
        public void Validate_ValidSettings_ReturnsNoErrors_Test() {
            Assert.That(StowageSettingsValidator.Validate(Base()), Is.Empty);
        }

        [TestCase(9)]
        [TestCase(3601)]
        [TestCase(0)]
        public void Validate_PollIntervalOutOfRange_ReturnsError_Test(int seconds) {
            AssertSingleError(
                Base() with { PollIntervalSeconds = seconds },
                "pollIntervalSeconds",
                new LocalizedText(TextCodes.PollIntervalRange));
        }

        [TestCase(10)]
        [TestCase(3600)]
        public void Validate_PollIntervalAtBounds_ReturnsNoErrors_Test(int seconds) {
            Assert.That(StowageSettingsValidator.Validate(Base() with { PollIntervalSeconds = seconds }), Is.Empty);
        }

        [TestCase(0)]
        [TestCase(3651)]
        public void Validate_RetentionOutOfRange_ReturnsError_Test(int days) {
            AssertSingleError(
                Base() with { RetentionDays = days },
                "retentionDays",
                new LocalizedText(TextCodes.RetentionRange));
        }

        [Test]
        public void Validate_NullPathMapping_ReturnsError_Test() {
            AssertSingleError(Base() with { PathMapping = null! }, "pathMapping", NotSet);
        }

        [TestCase("downloads")]
        [TestCase("")]
        public void Validate_TransmissionDirNotAbsolute_ReturnsError_Test(string dir) {
            AssertSingleError(
                Base() with { PathMapping = new PathMapping(dir, "VIDEO/Downloads") },
                "pathMapping.transmissionDownloadDir",
                new LocalizedText(TextCodes.DownloadDirNotAbsolute));
        }

        [Test]
        public void Validate_NullTransmissionDir_ReturnsError_Test() {
            AssertSingleError(
                Base() with { PathMapping = new PathMapping(null!, "VIDEO/Downloads") },
                "pathMapping.transmissionDownloadDir",
                new LocalizedText(TextCodes.DownloadDirNotAbsolute));
        }

        [Test]
        public void Validate_LibrarySourceDirWithParentSegment_ReturnsError_Test() {
            AssertSingleError(
                Base() with { PathMapping = new PathMapping("/downloads", "VIDEO/../Downloads") },
                "pathMapping.librarySourceDir",
                new LocalizedText(TextCodes.PathDotSegment, ("path", "VIDEO/../Downloads"), ("segment", "..")));
        }

        [Test]
        public void Validate_EmptyLibrarySourceDir_ReturnsError_Test() {
            AssertSingleError(
                Base() with { PathMapping = new PathMapping("/downloads", "") },
                "pathMapping.librarySourceDir",
                new LocalizedText(TextCodes.PathNotSet));
        }

        [TestCase("", "", "")]
        [TestCase("http://192.168.1.47:9091/transmission/rpc", "", "")]
        [TestCase("https://nas.example/tr/rpc/", "media", "s3cret")]
        [TestCase("http://transmission:9091/transmission/rpc", "media", null)]
        public void Validate_ValidTransmission_ReturnsNoErrors_Test(string url, string user, string? password) {
            StowageSettings settings = Base() with { Transmission = new TransmissionConnection(url, user, password) };

            Assert.That(StowageSettingsValidator.Validate(settings), Is.Empty);
        }

        [TestCase("ftp://nas.local/transmission/rpc")]
        [TestCase("http:///transmission/rpc")]
        [TestCase("http://nas.local:9091/transmission/rpc?debug=1")]
        [TestCase("http://nas.local:9091/transmission/rpc#top")]
        [TestCase("nas.local:9091")]
        public void Validate_InvalidTransmissionUrl_ReturnsError_Test(string url) {
            AssertSingleError(
                Base() with { Transmission = new TransmissionConnection(url, "", "") },
                "transmission.url",
                new LocalizedText(TextCodes.TransmissionUrlInvalid));
        }

        [TestCase("http://media:s3cret@nas.local:9091/transmission/rpc")]
        [TestCase("http://media@nas.local:9091/transmission/rpc")]
        public void Validate_CredentialsInTransmissionUrl_ReturnsError_Test(string url) {
            AssertSingleError(
                Base() with { Transmission = new TransmissionConnection(url, "", "") },
                "transmission.url",
                new LocalizedText(TextCodes.TransmissionUrlCredentials));
        }

        [Test]
        public void Validate_PasswordWithoutUser_ReturnsErrorOnUser_Test() {
            AssertSingleError(
                Base() with { Transmission = new TransmissionConnection("http://nas.local:9091/transmission/rpc", "", "s3cret") },
                "transmission.user",
                new LocalizedText(TextCodes.PasswordWithoutUser));
        }

        [Test]
        public void Validate_NullTransmission_ReturnsError_Test() {
            AssertSingleError(Base() with { Transmission = null! }, "transmission", NotSet);
        }

        [Test]
        public void Validate_NullTransmissionUrlAndUser_ReturnsErrors_Test() {
            StowageSettings settings = Base() with { Transmission = new TransmissionConnection(null!, null!, null) };

            Assert.That(
                StowageSettingsValidator.Validate(settings),
                Is.EqualTo(new[] {
                    new ValidationError("transmission.url", NotSet),
                    new ValidationError("transmission.user", NotSet)
                }));
        }

        [Test]
        public void Validate_NullCategories_ReturnsError_Test() {
            StowageSettings settings = Base() with { Categories = null! };

            Assert.That(
                StowageSettingsValidator.Validate(settings).Where(e => e.Field == "categories"),
                Is.EqualTo(new[] { new ValidationError("categories", NotSet) }));
        }

        [Test]
        public void Validate_NullRules_ReturnsError_Test() {
            AssertSingleError(Base() with { Rules = null! }, "rules", NotSet);
        }

        [Test]
        public void Validate_NullCategory_ReturnsError_Test() {
            StowageSettings settings = Base() with { Categories = [null!] };

            Assert.That(
                StowageSettingsValidator.Validate(settings).Where(e => e.Field.StartsWith("categories")),
                Is.EqualTo(new[] { new ValidationError("categories[0]", NotSet) }));
        }

        [Test]
        public void Validate_NullRule_ReturnsError_Test() {
            AssertSingleError(Base() with { Rules = [null!] }, "rules[0]", NotSet);
        }

        [Test]
        public void Validate_DuplicateCategoryId_ReturnsErrorForSecondOccurrence_Test() {
            StowageSettings settings = WithCategory(Base(), 1, c => c with { Id = Base().Categories[0].Id });

            Assert.That(
                StowageSettingsValidator.Validate(settings).Where(e => e.Field.StartsWith("categories")),
                Is.EqualTo(new[] { new ValidationError("categories[1].id", new LocalizedText(TextCodes.CategoryIdNotUnique)) }));
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase(null)]
        public void Validate_EmptyCategoryName_ReturnsError_Test(string? name) {
            AssertSingleError(
                WithCategory(Base(), 2, c => c with { Name = name! }),
                "categories[2].name",
                new LocalizedText(TextCodes.CategoryNameRequired));
        }

        [Test]
        public void Validate_NullDestination_ReturnsError_Test() {
            AssertSingleError(
                WithCategory(Base(), 1, c => c with { Destination = null! }),
                "categories[1].destination",
                NotSet);
        }

        [Test]
        public void Validate_DestinationWithParentSegment_ReturnsError_Test() {
            AssertSingleError(
                WithCategory(Base(), 1, c => c with { Destination = "VIDEO/../Movies" }),
                "categories[1].destination",
                new LocalizedText(TextCodes.PathDotSegment, ("path", "VIDEO/../Movies"), ("segment", "..")));
        }

        [TestCase("VIDEO/Downloads")]
        [TestCase("VIDEO/Downloads/Sorted")]
        public void Validate_DestinationInsideDownloads_ReturnsError_Test(string destination) {
            AssertSingleError(
                WithCategory(Base(), 1, c => c with { Destination = destination }),
                "categories[1].destination",
                new LocalizedText(TextCodes.DestinationInsideDownloads));
        }

        [Test]
        public void Validate_DestinationContainingDownloads_ReturnsError_Test() {
            AssertSingleError(
                WithCategory(Base(), 1, c => c with { Destination = "VIDEO" }),
                "categories[1].destination",
                new LocalizedText(TextCodes.DestinationContainsDownloads));
        }

        [Test]
        public void Validate_DestinationWithSimilarPrefix_ReturnsNoErrors_Test() {
            StowageSettings settings = WithCategory(Base(), 1, c => c with { Destination = "VIDEO/Downloads2/Movies" });

            Assert.That(StowageSettingsValidator.Validate(settings), Is.Empty);
        }

        [Test]
        public void Validate_UnknownTemplateToken_ReturnsError_Test() {
            AssertSingleError(
                WithCategory(Base(), SeriesIndex, c => c with { Template = "{title}/{year}" }),
                "categories[0].template",
                new LocalizedText(TextCodes.UnknownToken, ("token", "{year}"), ("allowed", "{name}, {title}, {season}")));
        }

        [Test]
        public void Validate_UnbalancedBraceInTemplate_ReturnsError_Test() {
            AssertSingleError(
                WithCategory(Base(), SeriesIndex, c => c with { Template = "{title/Season" }),
                "categories[0].template",
                new LocalizedText(TextCodes.MalformedToken));
        }

        [Test]
        public void Validate_TemplateRendersInvalidPath_ReturnsError_Test() {
            AssertSingleError(
                WithCategory(Base(), SeriesIndex, c => c with { Template = "{title}//Season {season:00}" }),
                "categories[0].template",
                new LocalizedText(TextCodes.PathEmptySegment, ("path", "x//Season 1")));
        }

        [Test]
        public void Validate_EmptyTemplateForTemplateLayout_ReturnsError_Test() {
            AssertSingleError(
                WithCategory(Base(), SeriesIndex, c => c with { Template = "" }),
                "categories[0].template",
                new LocalizedText(TextCodes.PathNotSet));
        }

        [Test]
        public void Validate_NullNamePatternForTemplateLayout_ReturnsNotSet_Test() {
            AssertSingleError(
                WithCategory(Base(), SeriesIndex, c => c with { NamePattern = null! }),
                "categories[0].namePattern",
                NotSet);
        }

        [Test]
        public void Validate_NamePatternDoesNotCompile_ReturnsErrorWithDotNetMessage_Test() {
            AssertSingleErrorWithCode(
                WithCategory(Base(), SeriesIndex, c => c with { NamePattern = "(?<artist>" }),
                "categories[0].namePattern",
                TextCodes.PatternNotCompiled);
        }

        [TestCase("(?<_artist>.+)", "_artist")]
        [TestCase("(?<артист>.+)", "артист")]
        public void Validate_InvalidGroupName_ReturnsError_Test(string pattern, string groupName) {
            AssertSingleError(
                WithCategory(Base(), SeriesIndex, c => c with { NamePattern = pattern, Template = "{name}" }),
                "categories[0].namePattern",
                new LocalizedText(TextCodes.GroupNameInvalid, ("group", groupName)));
        }

        [Test]
        public void Validate_ValidGroupNames_AreAllowedInTemplate_Test() {
            StowageSettings settings = WithCategory(
                Base(),
                SeriesIndex,
                c => c with { NamePattern = "^(?<artist>.+?) - (?<album2>.+)$", Template = "{artist}/{album2}/{title}" });

            Assert.That(StowageSettingsValidator.Validate(settings), Is.Empty);
        }

        [Test]
        public void Validate_UnknownTokenWithGroups_ListsGroupsAmongAllowed_Test() {
            AssertSingleError(
                WithCategory(
                    Base(),
                    SeriesIndex,
                    c => c with { NamePattern = "^(?<artist>.+?) - (?<album>.+)$", Template = "{band}/{album}" }),
                "categories[0].template",
                new LocalizedText(TextCodes.UnknownToken, ("token", "{band}"), ("allowed", "{name}, {title}, {season}, {artist}, {album}")));
        }

        [Test]
        public void Validate_NumberFormatOnAnyToken_IsAllowed_Test() {
            StowageSettings settings = WithCategory(
                Base(),
                SeriesIndex,
                c => c with { NamePattern = "(?<disc>[0-9]+)", Template = "{title}/CD {disc:00}/{name:00}" });

            Assert.That(StowageSettingsValidator.Validate(settings), Is.Empty);
        }

        [Test]
        public void Validate_UnknownTokenWhenNamePatternDoesNotCompile_ReportsOnlyPattern_Test() {
            AssertSingleErrorWithCode(
                WithCategory(Base(), SeriesIndex, c => c with { NamePattern = "(", Template = "{artist}" }),
                "categories[0].namePattern",
                TextCodes.PatternNotCompiled);
        }

        [TestCase(CategoryLayout.Flatten)]
        [TestCase(CategoryLayout.PreserveStructure)]
        public void Validate_BrokenTemplateFieldsForOtherLayouts_AreNotChecked_Test(CategoryLayout layout) {
            StowageSettings settings = WithCategory(
                Base(),
                SeriesIndex,
                c => c with { Layout = layout, NamePattern = "(?<_x>", Template = "{band" });

            Assert.That(StowageSettingsValidator.Validate(settings), Is.Empty);
        }

        [Test]
        public void Validate_NullNamePatternForOtherLayout_IsNotChecked_Test() {
            StowageSettings settings = WithCategory(
                Base(),
                SeriesIndex,
                c => c with { Layout = CategoryLayout.Flatten, NamePattern = null!, Template = null! });

            Assert.That(StowageSettingsValidator.Validate(settings), Is.Empty);
        }

        public void Validate_InvalidTemplateForOtherLayout_IsNotChecked_Test() {
            StowageSettings settings = WithCategory(
                Base(),
                1,
                c => c with { Layout = CategoryLayout.PreserveStructure, Template = "{year}" });

            Assert.That(StowageSettingsValidator.Validate(settings), Is.Empty);
        }

        [Test]
        public void Validate_NegativeMinFileSize_ReturnsError_Test() {
            AssertSingleError(
                WithCategory(Base(), 1, c => c with { MinFileSizeMiB = -1 }),
                "categories[1].minFileSizeMiB",
                new LocalizedText(TextCodes.MinFileSizeNegative));
        }

        [Test]
        public void Validate_NullIncludeExtensions_ReturnsError_Test() {
            AssertSingleError(
                WithCategory(Base(), 1, c => c with { IncludeExtensions = null! }),
                "categories[1].includeExtensions",
                NotSet);
        }

        [Test]
        public void Validate_CategoryAfterThresholdWithoutThresholds_ReturnsError_Test() {
            AssertSingleError(
                WithCategory(Base(), 1, c => c with { Cleanup = new CleanupPolicy(CleanupKind.AfterThreshold, null, 0) }),
                "categories[1].cleanup.kind",
                new LocalizedText(TextCodes.ThresholdRequired));
        }

        [Test]
        public void Validate_CategoryCleanupOnMoveAction_IsNotChecked_Test() {
            StowageSettings settings = WithCategory(
                Base(),
                1,
                c => c with {
                    Action = FileAction.Move,
                    Cleanup = new CleanupPolicy(CleanupKind.AfterThreshold, null, null)
                });

            Assert.That(StowageSettingsValidator.Validate(settings), Is.Empty);
        }

        [Test]
        public void Validate_DefaultCleanupAfterThresholdWithoutThresholds_ReturnsError_Test() {
            AssertSingleError(
                Base() with { DefaultCleanup = new CleanupPolicy(CleanupKind.AfterThreshold, null, null) },
                "defaultCleanup.kind",
                new LocalizedText(TextCodes.ThresholdRequired));
        }

        [Test]
        public void Validate_NullDefaultCleanup_ReturnsError_Test() {
            AssertSingleError(Base() with { DefaultCleanup = null! }, "defaultCleanup", NotSet);
        }

        [TestCase(-1.0)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void Validate_InvalidSeedDays_ReturnsError_Test(double seedDays) {
            AssertSingleError(
                Base() with { DefaultCleanup = new CleanupPolicy(CleanupKind.Never, seedDays, null) },
                "defaultCleanup.seedDays",
                new LocalizedText(TextCodes.SeedDaysInvalid));
        }

        [TestCase(-0.5)]
        [TestCase(double.NaN)]
        [TestCase(double.NegativeInfinity)]
        public void Validate_InvalidRatio_ReturnsError_Test(double ratio) {
            AssertSingleError(
                Base() with { DefaultCleanup = new CleanupPolicy(CleanupKind.Never, null, ratio) },
                "defaultCleanup.ratio",
                new LocalizedText(TextCodes.RatioInvalid));
        }

        [Test]
        public void Validate_DuplicateRuleId_ReturnsErrorForSecondOccurrence_Test() {
            StowageSettings settings = WithRule(Base(), 1, r => r with { Id = Base().Rules[0].Id });

            AssertSingleError(settings, "rules[1].id", new LocalizedText(TextCodes.RuleIdNotUnique));
        }

        [Test]
        public void Validate_EmptyRuleName_ReturnsError_Test() {
            AssertSingleError(
                WithRule(Base(), LabelRuleIndex, r => r with { Name = " " }),
                "rules[0].name",
                new LocalizedText(TextCodes.RuleNameRequired));
        }

        [Test]
        public void Validate_RuleWithUnknownCategory_ReturnsError_Test() {
            AssertSingleError(
                WithRule(Base(), 3, r => r with { CategoryId = Guid.NewGuid() }),
                "rules[3].categoryId",
                new LocalizedText(TextCodes.RuleCategoryMissing));
        }

        [Test]
        public void Validate_RuleWithoutConditions_ReturnsError_Test() {
            AssertSingleError(
                WithRule(Base(), LabelRuleIndex, r => r with { Labels = [] }),
                "rules[0]",
                new LocalizedText(TextCodes.ConditionRequired));
        }

        [Test]
        public void Validate_InvalidNamePattern_ReturnsError_Test() {
            AssertSingleError(
                WithRule(Base(), LabelRuleIndex, r => r with { NamePattern = "(" }),
                "rules[0].namePattern",
                new LocalizedText(TextCodes.RulePatternInvalid));
        }

        [Test]
        public void Validate_NullNamePattern_ReturnsError_Test() {
            AssertSingleError(
                WithRule(Base(), LabelRuleIndex, r => r with { NamePattern = null! }),
                "rules[0].namePattern",
                NotSet);
        }

        [Test]
        public void Validate_NullLabels_ReturnsError_Test() {
            AssertSingleError(
                WithRule(Base(), LabelRuleIndex, r => r with { Labels = null! }),
                "rules[0].labels",
                NotSet);
        }

        [Test]
        public void Validate_NullTrackerDomain_ReturnsError_Test() {
            AssertSingleError(
                WithRule(Base(), LabelRuleIndex, r => r with { TrackerDomain = null! }),
                "rules[0].trackerDomain",
                NotSet);
        }

        [Test]
        public void Validate_NullExtensions_ReturnsError_Test() {
            AssertSingleError(
                WithRule(Base(), LabelRuleIndex, r => r with { Extensions = null! }),
                "rules[0].extensions",
                NotSet);
        }

        [TestCase(0)]
        [TestCase(101)]
        public void Validate_ExtensionShareOutOfRange_ReturnsError_Test(int share) {
            AssertSingleError(
                WithRule(Base(), ExtensionRuleIndex, r => r with { MinExtensionSharePercent = share }),
                "rules[4].minExtensionSharePercent",
                new LocalizedText(TextCodes.ExtensionShareRange));
        }

        [Test]
        public void Validate_MaxMatchingFilesBelowOne_ReturnsError_Test() {
            AssertSingleError(
                WithRule(Base(), ExtensionRuleIndex, r => r with { MaxMatchingFiles = 0 }),
                "rules[4].maxMatchingFiles",
                new LocalizedText(TextCodes.MaxFilesMin));
        }

        [Test]
        public void Validate_MaxMatchingFilesWithoutExtensions_ReturnsError_Test() {
            AssertSingleError(
                WithRule(Base(), LabelRuleIndex, r => r with { MaxMatchingFiles = 1 }),
                "rules[0].maxMatchingFiles",
                new LocalizedText(TextCodes.MaxFilesNeedsExtensions));
        }
    }
}
