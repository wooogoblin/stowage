using Stowage.Core.Planning;
using Stowage.Core.Settings;
using Stowage.Core.Texts;
using Stowage.Core.Torrents;

namespace Stowage.Core.Tests.Planning {
    [TestFixture]
    public class PlacementPlanBuilderTests {
        static readonly Guid CategoryId = new("33333333-3333-3333-3333-333333333333");
        static readonly StowageSettings Settings = DefaultSettingsBuilder.Build() with {
            PathMapping = new PathMapping("/downloads", "VIDEO/Downloads")
        };

        static readonly Category Movies = new(
            CategoryId,
            "Movies",
            "VIDEO/Movies",
            CategoryLayout.PreserveStructure,
            "",
            "",
            false,
            false,
            NameMismatchPolicy.Skip,
            FileAction.Hardlink,
            CollisionPolicy.Fail,
            [],
            false,
            0,
            null);

        static TorrentBuilder Movie() {
            return TorrentBuilder.Create("Sicario.2015.1080p.BluRay")
                .In("/downloads/movies")
                .WithFile("Sicario.2015.1080p.BluRay/Sicario.2015.1080p.BluRay.mkv", 12 * TorrentBuilder.GiB);
        }

        static PlannedFile MovieFile(string destination = "VIDEO/Movies/Sicario.2015.1080p.BluRay/Sicario.2015.1080p.BluRay.mkv") {
            return new PlannedFile(
                "VIDEO/Downloads/movies/Sicario.2015.1080p.BluRay/Sicario.2015.1080p.BluRay.mkv",
                destination,
                FileAction.Hardlink,
                12 * TorrentBuilder.GiB);
        }

        [Test]
        public void Build_PreserveStructure_KeepsFilePath_Test() {
            PlacementPlan plan = PlacementPlanBuilder.Build(Movie().Build(), Movies, Settings);

            Assert.That(plan.Files, Is.EqualTo(new[] { MovieFile() }));
            Assert.That(plan.SkippedFiles, Is.Empty);
            Assert.That(plan.CoversAllFiles, Is.True);
            Assert.That(plan.Error, Is.Null);
            Assert.That(plan.CategoryId, Is.EqualTo(CategoryId));
            Assert.That(plan.DestinationRoot, Is.EqualTo("VIDEO/Movies"));
        }

        [Test]
        public void Build_Flatten_KeepsOnlyFileName_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Pink.Floyd.-.The.Wall.1979.FLAC")
                .WithFile("Pink.Floyd.-.The.Wall.1979.FLAC/CD1/01.In.the.Flesh.flac", 31 * TorrentBuilder.MiB)
                .WithFile("Pink.Floyd.-.The.Wall.1979.FLAC/CD2/01.Hey.You.flac", 28 * TorrentBuilder.MiB)
                .Build();
            Category category = Movies with { Destination = "Music/Pink Floyd", Layout = CategoryLayout.Flatten };

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, category, Settings);

            Assert.That(
                plan.Files,
                Is.EqualTo(new[] {
                    new PlannedFile(
                        "VIDEO/Downloads/Pink.Floyd.-.The.Wall.1979.FLAC/CD1/01.In.the.Flesh.flac",
                        "Music/Pink Floyd/01.In.the.Flesh.flac",
                        FileAction.Hardlink,
                        31 * TorrentBuilder.MiB),
                    new PlannedFile(
                        "VIDEO/Downloads/Pink.Floyd.-.The.Wall.1979.FLAC/CD2/01.Hey.You.flac",
                        "Music/Pink Floyd/01.Hey.You.flac",
                        FileAction.Hardlink,
                        28 * TorrentBuilder.MiB)
                }));
            Assert.That(plan.Error, Is.Null);
        }

        [Test]
        public void Build_Template_RendersTemplateAndAppendsFileName_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Severance.S02.1080p.WEB-DL")
                .In("/downloads/tv")
                .WithFile("Severance.S02.1080p.WEB-DL/Severance.S02E03.1080p.WEB-DL.mkv", 2 * TorrentBuilder.GiB)
                .Build();
            Category category = Movies with {
                Destination = "TV",
                Layout = CategoryLayout.Template,
                Template = "{title}/Season {season:00}"
            };

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, category, Settings);

            Assert.That(
                plan.Files,
                Is.EqualTo(new[] {
                    new PlannedFile(
                        "VIDEO/Downloads/tv/Severance.S02.1080p.WEB-DL/Severance.S02E03.1080p.WEB-DL.mkv",
                        "TV/Severance/Season 02/Severance.S02E03.1080p.WEB-DL.mkv",
                        FileAction.Hardlink,
                        2 * TorrentBuilder.GiB)
                }));
        }

        [Test]
        public void Build_MoveAction_PlansHardlinks_Test() {
            PlacementPlan plan = PlacementPlanBuilder.Build(Movie().Build(), Movies with { Action = FileAction.Move }, Settings);

            Assert.That(plan.Files, Is.EqualTo(new[] { MovieFile() }));
            Assert.That(plan.Error, Is.Null);
        }

        [Test]
        public void Build_CopyAction_PlansCopies_Test() {
            PlacementPlan plan = PlacementPlanBuilder.Build(Movie().Build(), Movies with { Action = FileAction.Copy }, Settings);

            Assert.That(plan.Files, Is.EqualTo(new[] { MovieFile() with { Action = FileAction.Copy } }));
        }

        [Test]
        public void Build_DownloadDirIsMappingRoot_UsesLibrarySourceRoot_Test() {
            PlacementPlan plan = PlacementPlanBuilder.Build(Movie().In("/downloads").Build(), Movies, Settings);

            Assert.That(
                plan.Files.Select(f => f.Source),
                Is.EqualTo(new[] { "VIDEO/Downloads/Sicario.2015.1080p.BluRay/Sicario.2015.1080p.BluRay.mkv" }));
        }

        [Test]
        public void Build_UnwantedFile_IsSkippedAndPlanDoesNotCoverAllFiles_Test() {
            TorrentDto torrent = Movie()
                .WithFile("Sicario.2015.1080p.BluRay/Sicario.rus.srt", 90_000, wanted: false)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Movies, Settings);

            Assert.That(plan.Files, Is.EqualTo(new[] { MovieFile() }));
            Assert.That(
                plan.SkippedFiles,
                Is.EqualTo(new[] { new SkippedFile("Sicario.2015.1080p.BluRay/Sicario.rus.srt", SkipReason.NotWanted, null) }));
            Assert.That(plan.CoversAllFiles, Is.False);
            Assert.That(plan.Error, Is.Null);
        }

        [Test]
        public void Build_ExtensionNotIncluded_IsSkipped_Test() {
            TorrentDto torrent = Movie()
                .WithFile("Sicario.2015.1080p.BluRay/Sicario.rus.srt", 90_000)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Movies with { IncludeExtensions = ["mkv", "MP4"] }, Settings);

            Assert.That(plan.Files, Is.EqualTo(new[] { MovieFile() }));
            Assert.That(
                plan.SkippedFiles,
                Is.EqualTo(new[] {
                    new SkippedFile("Sicario.2015.1080p.BluRay/Sicario.rus.srt", SkipReason.ExtensionFiltered, null)
                }));
        }

        [Test]
        public void Build_ExtraFileWithSkipExtras_IsSkipped_Test() {
            TorrentDto torrent = Movie()
                .WithFile("Sicario.2015.1080p.BluRay/Sicario.2015.1080p.BluRay.nfo", 3_200)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Movies with { SkipExtras = true }, Settings);

            Assert.That(plan.Files, Is.EqualTo(new[] { MovieFile() }));
            Assert.That(
                plan.SkippedFiles,
                Is.EqualTo(new[] {
                    new SkippedFile("Sicario.2015.1080p.BluRay/Sicario.2015.1080p.BluRay.nfo", SkipReason.Extra, null)
                }));
        }

        [Test]
        public void Build_ExtraFileWithoutSkipExtras_IsPlanned_Test() {
            TorrentDto torrent = Movie()
                .WithFile("Sicario.2015.1080p.BluRay/Sicario.2015.1080p.BluRay.nfo", 3_200)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Movies, Settings);

            Assert.That(plan.Files.Count, Is.EqualTo(2));
            Assert.That(plan.CoversAllFiles, Is.True);
        }

        [Test]
        public void Build_FileSmallerThanMinimum_IsSkipped_Test() {
            TorrentDto torrent = Movie()
                .WithFile("Sicario.2015.1080p.BluRay/Sample/sample.mkv", 49 * TorrentBuilder.MiB)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Movies with { MinFileSizeMiB = 50 }, Settings);

            Assert.That(plan.Files, Is.EqualTo(new[] { MovieFile() }));
            Assert.That(
                plan.SkippedFiles,
                Is.EqualTo(new[] { new SkippedFile("Sicario.2015.1080p.BluRay/Sample/sample.mkv", SkipReason.TooSmall, null) }));
        }

        [Test]
        public void Build_FileExactlyMinimumSize_IsPlanned_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Pack")
                .WithFile("Pack/a.mkv", 50 * TorrentBuilder.MiB)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Movies with { MinFileSizeMiB = 50 }, Settings);

            Assert.That(plan.Files.Count, Is.EqualTo(1));
        }

        [Test]
        public void Build_ExtraAndSmallFile_ReportsExtraFirst_Test() {
            TorrentDto torrent = Movie()
                .WithFile("Sicario.2015.1080p.BluRay/sample.mkv", 10 * TorrentBuilder.MiB)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Movies with { SkipExtras = true, MinFileSizeMiB = 50 }, Settings);

            Assert.That(plan.SkippedFiles.Select(s => s.Reason), Is.EqualTo(new[] { SkipReason.Extra }));
        }

        [Test]
        public void Build_InvalidNameAndFilteredExtension_ReportsInvalidName_Test() {
            TorrentDto torrent = Movie()
                .WithFile("Sicario.2015.1080p.BluRay/bad\tname.srt", 90_000)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Movies with { IncludeExtensions = ["mkv"] }, Settings);

            Assert.That(
                plan.SkippedFiles,
                Is.EqualTo(new[] {
                    new SkippedFile(
                        "Sicario.2015.1080p.BluRay/bad\tname.srt",
                        SkipReason.InvalidName,
                        new LocalizedText(TextCodes.PathInvalidChars, ("path", "Sicario.2015.1080p.BluRay/bad\tname.srt")))
                }));
        }

        [Test]
        public void Build_UnwantedFileWithInvalidName_ReportsNotWanted_Test() {
            TorrentDto torrent = Movie()
                .WithFile("Sicario.2015.1080p.BluRay/bad\tname.srt", 90_000, wanted: false)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Movies, Settings);

            Assert.That(plan.SkippedFiles.Select(s => s.Reason), Is.EqualTo(new[] { SkipReason.NotWanted }));
        }

        [Test]
        public void Build_OneInvalidName_SkipsOnlyThatFile_Test() {
            TorrentDto torrent = Movie()
                .WithFile("Sicario.2015.1080p.BluRay/bad\tname.mkv", TorrentBuilder.GiB)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Movies, Settings);

            Assert.That(plan.Error, Is.Null);
            Assert.That(plan.Files, Is.EqualTo(new[] { MovieFile() }));
            Assert.That(plan.SkippedFiles.Select(s => s.Reason), Is.EqualTo(new[] { SkipReason.InvalidName }));
            Assert.That(plan.CoversAllFiles, Is.False);
        }

        [Test]
        public void Build_DestinationWithParentSegment_SkipsFileAsInvalidName_Test() {
            PlacementPlan plan = PlacementPlanBuilder.Build(Movie().Build(), Movies with { Destination = "VIDEO/../x" }, Settings);

            Assert.That(
                plan.SkippedFiles,
                Is.EqualTo(new[] {
                    new SkippedFile(
                        "Sicario.2015.1080p.BluRay/Sicario.2015.1080p.BluRay.mkv",
                        SkipReason.InvalidName,
                        new LocalizedText(TextCodes.PathDotSegment, ("path", "VIDEO/../x/Sicario.2015.1080p.BluRay/Sicario.2015.1080p.BluRay.mkv"), ("segment", "..")))
                }));
            Assert.That(plan.Error, Is.EqualTo(new LocalizedText(TextCodes.AllFilesFiltered)));
        }

        [Test]
        public void Build_TemplateSeasonInTorrentName_PlansAllFiles_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Severance.S02.1080p.WEB-DL")
                .In("/downloads/tv")
                .WithFile("Severance.S02.1080p.WEB-DL/Severance.S02E03.mkv", 2 * TorrentBuilder.GiB)
                .WithFile("Severance.S02.1080p.WEB-DL/Extras/Making.of.mkv", TorrentBuilder.GiB)
                .Build();
            Category category = Movies with {
                Layout = CategoryLayout.Template,
                Template = "{title}/Season {season:00}"
            };

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, category, Settings);

            Assert.That(plan.Files.Count, Is.EqualTo(2));
            Assert.That(plan.SkippedFiles, Is.Empty);
        }

        [Test]
        public void Build_TemplateCannotFindSeason_ReportsTemplateFailedPerFile_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Fallout.Collection")
                .WithFile("Fallout.Season.2/e01.mkv", 2 * TorrentBuilder.GiB)
                .WithFile("Extras/Making.of.mkv", TorrentBuilder.GiB)
                .Build();
            Category category = Movies with {
                Layout = CategoryLayout.Template,
                Template = "{title}/Season {season:00}"
            };

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, category, Settings);

            Assert.That(plan.Files.Select(f => f.Destination), Is.EqualTo(new[] { "VIDEO/Movies/Fallout/Season 02/e01.mkv" }));
            Assert.That(
                plan.SkippedFiles,
                Is.EqualTo(new[] {
                    new SkippedFile(
                        "Extras/Making.of.mkv",
                        SkipReason.TemplateFailed,
                        new LocalizedText(TextCodes.TokenNoValue, ("name", "Extras/Making.of.mkv"), ("token", "{season}")))
                }));
        }

        [Test]
        public void Build_EmptyDestination_ReturnsError_Test() {
            PlacementPlan plan = PlacementPlanBuilder.Build(Movie().Build(), Movies with { Destination = "" }, Settings);

            Assert.That(plan.Error, Is.EqualTo(new LocalizedText(TextCodes.CategoryDestinationMissing, ("category", "Movies"))));
            Assert.That(plan.Files, Is.Empty);
            Assert.That(plan.CoversAllFiles, Is.False);
        }

        [Test]
        public void Build_DownloadDirOutsideMapping_ReturnsError_Test() {
            PlacementPlan plan = PlacementPlanBuilder.Build(Movie().In("/data/other").Build(), Movies, Settings);

            Assert.That(plan.Error, Is.EqualTo(new LocalizedText(TextCodes.OutsideDownloadDir, ("path", "/data/other"), ("downloadDir", "/downloads"))));
            Assert.That(plan.Files, Is.Empty);
        }

        [Test]
        public void Build_AllFilesFiltered_ReturnsErrorAndKeepsSkippedFiles_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Sicario.2015.1080p.BluRay")
                .WithFile("Sicario.2015.1080p.BluRay/Sicario.mkv", 12 * TorrentBuilder.GiB, wanted: false)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Movies, Settings);

            Assert.That(plan.Error, Is.EqualTo(new LocalizedText(TextCodes.AllFilesFiltered)));
            Assert.That(plan.Files, Is.Empty);
            Assert.That(
                plan.SkippedFiles,
                Is.EqualTo(new[] { new SkippedFile("Sicario.2015.1080p.BluRay/Sicario.mkv", SkipReason.NotWanted, null) }));
        }

        [Test]
        public void Build_TwoFilesToOnePath_ReturnsError_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Pink.Floyd.-.The.Wall.1979.FLAC")
                .WithFile("Pink.Floyd.-.The.Wall.1979.FLAC/CD1/01.flac", 31 * TorrentBuilder.MiB)
                .WithFile("Pink.Floyd.-.The.Wall.1979.FLAC/CD2/01.flac", 28 * TorrentBuilder.MiB)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Movies with { Layout = CategoryLayout.Flatten }, Settings);

            Assert.That(plan.Error, Is.EqualTo(new LocalizedText(TextCodes.DuplicateDestination, ("path", "VIDEO/Movies/01.flac"))));
            Assert.That(plan.Files, Is.Empty);
        }

        [Test]
        public void Build_FileCoincidesWithDirectoryOfAnotherFile_ReturnsError_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Pack")
                .WithFile("Pack/extras", 1_000)
                .WithFile("Pack/extras/making.of.mkv", TorrentBuilder.GiB)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Movies, Settings);

            Assert.That(plan.Error, Is.EqualTo(new LocalizedText(TextCodes.DirectoryClash, ("path", "VIDEO/Movies/Pack/extras"))));
            Assert.That(plan.Files, Is.Empty);
        }

        [Test]
        public void Build_MoveWithSkippedFile_ReturnsError_Test() {
            TorrentDto torrent = Movie()
                .WithFile("Sicario.2015.1080p.BluRay/Sicario.rus.srt", 90_000, wanted: false)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Movies with { Action = FileAction.Move }, Settings);

            Assert.That(plan.Error, Is.EqualTo(new LocalizedText(TextCodes.MoveNeedsAllFiles, ("count", "1"))));
            Assert.That(plan.Files, Is.Empty);
            Assert.That(plan.CoversAllFiles, Is.False);
        }

        [Test]
        public void Build_CoversAllFilesWhenAllWantedAndPlanned_ReturnsTrue_Test() {
            TorrentDto torrent = Movie()
                .WithFile("Sicario.2015.1080p.BluRay/Sicario.rus.srt", 90_000)
                .Build();

            Assert.That(PlacementPlanBuilder.Build(torrent, Movies, Settings).CoversAllFiles, Is.True);
        }

        static readonly Category Music = Movies with {
            Name = "Music",
            Destination = "Music",
            Layout = CategoryLayout.Template,
            Template = "{artist}/{year} - {album}",
            NamePattern = @"^(?<artist>.+?) - (?<album>.+?) \((?<year>[0-9]{4})\)",
            KeepSubfolders = true
        };

        static TorrentBuilder Album(string name) {
            return TorrentBuilder.Create(name).In("/downloads/music");
        }

        [Test]
        public void Build_TemplateWithNameParsing_PlacesFilesUnderParsedFolders_Test() {
            TorrentDto torrent = Album("Pink Floyd - The Wall (1979) [FLAC]")
                .WithFile("Pink Floyd - The Wall (1979) [FLAC]/01.In the Flesh.flac", 31 * TorrentBuilder.MiB)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Music, Settings);

            Assert.That(
                plan.Files,
                Is.EqualTo(new[] {
                    new PlannedFile(
                        "VIDEO/Downloads/music/Pink Floyd - The Wall (1979) [FLAC]/01.In the Flesh.flac",
                        "Music/Pink Floyd/1979 - The Wall/01.In the Flesh.flac",
                        FileAction.Hardlink,
                        31 * TorrentBuilder.MiB)
                }));
            Assert.That(plan.Warning, Is.Null);
            Assert.That(plan.Error, Is.Null);
        }

        [Test]
        public void Build_KeepSubfoldersOnDiscFolders_KeepsDiscFoldersAndAvoidsConflict_Test() {
            TorrentDto torrent = Album("Pink Floyd - The Wall (1979) [FLAC]")
                .WithFile("Pink Floyd - The Wall (1979) [FLAC]/CD1/01.In the Flesh.flac", 31 * TorrentBuilder.MiB)
                .WithFile("Pink Floyd - The Wall (1979) [FLAC]/CD2/01.Hey You.flac", 28 * TorrentBuilder.MiB)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Music, Settings);

            Assert.That(
                plan.Files.Select(f => f.Destination),
                Is.EqualTo(new[] {
                    "Music/Pink Floyd/1979 - The Wall/CD1/01.In the Flesh.flac",
                    "Music/Pink Floyd/1979 - The Wall/CD2/01.Hey You.flac"
                }));
        }

        [Test]
        public void Build_NoKeepSubfoldersOnDiscFolders_ReportsConflict_Test() {
            TorrentDto torrent = Album("Pink Floyd - The Wall (1979) [FLAC]")
                .WithFile("Pink Floyd - The Wall (1979) [FLAC]/CD1/01.flac", 31 * TorrentBuilder.MiB)
                .WithFile("Pink Floyd - The Wall (1979) [FLAC]/CD2/01.flac", 28 * TorrentBuilder.MiB)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Music with { KeepSubfolders = false }, Settings);

            Assert.That(plan.Error, Is.EqualTo(new LocalizedText(TextCodes.DuplicateDestination, ("path", "Music/Pink Floyd/1979 - The Wall/01.flac"))));
            Assert.That(plan.Files, Is.Empty);
        }

        [Test]
        public void Build_KeepSubfoldersOnSingleFileTorrent_UsesFilePathAsTail_Test() {
            TorrentDto torrent = Album("Pink Floyd - Time (1973).flac")
                .WithFile("Pink Floyd - Time (1973).flac", 40 * TorrentBuilder.MiB)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Music, Settings);

            Assert.That(
                plan.Files.Select(f => f.Destination),
                Is.EqualTo(new[] { "Music/Pink Floyd/1973 - Time/Pink Floyd - Time (1973).flac" }));
        }

        [Test]
        public void Build_NameMismatchWithSkip_SkipsFileWithReason_Test() {
            TorrentDto torrent = Album("Pink Floyd – 1979 – The Wall")
                .WithFile("Pink Floyd – 1979 – The Wall/01.flac", 31 * TorrentBuilder.MiB)
                .Build();

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, Music, Settings);

            Assert.That(plan.Files, Is.Empty);
            Assert.That(
                plan.Error,
                Is.EqualTo(new LocalizedText(TextCodes.NamePatternMismatch, ("name", "Pink Floyd – 1979 – The Wall"), ("category", "Music"))));
            Assert.That(
                plan.SkippedFiles,
                Is.EqualTo(new[] {
                    new SkippedFile(
                        "Pink Floyd – 1979 – The Wall/01.flac",
                        SkipReason.TemplateFailed,
                        new LocalizedText(TextCodes.NamePatternMismatch, ("name", "Pink Floyd – 1979 – The Wall"), ("category", "Music")))
                }));
            Assert.That(plan.Warning, Is.Null);
        }

        [Test]
        public void Build_AllSkippedWithFilteredAndMismatchedFiles_ReturnsFirstTemplateError_Test() {
            TorrentDto torrent = Album("Collection")
                .WithFile("Collection/cover.jpg", TorrentBuilder.MiB)
                .WithFile("Collection/Unknown/01.flac", 31 * TorrentBuilder.MiB)
                .WithFile("Collection/Other/02.flac", 28 * TorrentBuilder.MiB)
                .Build();
            Category category = Music with {
                NamePattern = @"^Collection/(?<artist>.+?) - (?<album>.+?) \((?<year>[0-9]{4})\)/",
                MatchEachFile = true,
                IncludeExtensions = ["flac"]
            };

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, category, Settings);

            Assert.That(
                plan.Error,
                Is.EqualTo(new LocalizedText(TextCodes.NamePatternMismatch, ("name", "Collection/Unknown/01.flac"), ("category", "Music"))));
            Assert.That(
                plan.SkippedFiles.Select(s => s.Reason),
                Is.EqualTo(new[] { SkipReason.ExtensionFiltered, SkipReason.TemplateFailed, SkipReason.TemplateFailed }));
        }

        [Test]
        public void Build_MatchEachFileWithSkip_SkipsOnlyMismatchedFiles_Test() {
            TorrentDto torrent = Album("Collection")
                .WithFile("Collection/Pink Floyd - The Wall (1979)/01.flac", 31 * TorrentBuilder.MiB)
                .WithFile("Collection/Unknown/02.flac", 28 * TorrentBuilder.MiB)
                .Build();
            Category category = Music with {
                NamePattern = @"^Collection/(?<artist>.+?) - (?<album>.+?) \((?<year>[0-9]{4})\)/",
                MatchEachFile = true
            };

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, category, Settings);

            Assert.That(plan.Files.Select(f => f.Destination), Is.EqualTo(new[] { "Music/Pink Floyd/1979 - The Wall/Pink Floyd - The Wall (1979)/01.flac" }));
            Assert.That(plan.SkippedFiles.Select(s => s.Path), Is.EqualTo(new[] { "Collection/Unknown/02.flac" }));
            Assert.That(plan.CoversAllFiles, Is.False);
            Assert.That(plan.Warning, Is.Null);
        }

        [Test]
        public void Build_NameMismatchWithPreserveStructure_PlacesFilesAsInTorrentAndWarns_Test() {
            TorrentDto torrent = Album("Pink Floyd – 1979 – The Wall")
                .WithFile("Pink Floyd – 1979 – The Wall/CD1/01.flac", 31 * TorrentBuilder.MiB)
                .Build();
            Category category = Music with { NameMismatchPolicy = NameMismatchPolicy.PreserveStructure };

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, category, Settings);

            Assert.That(
                plan.Files,
                Is.EqualTo(new[] {
                    new PlannedFile(
                        "VIDEO/Downloads/music/Pink Floyd – 1979 – The Wall/CD1/01.flac",
                        "Music/Pink Floyd – 1979 – The Wall/CD1/01.flac",
                        FileAction.Hardlink,
                        31 * TorrentBuilder.MiB)
                }));
            Assert.That(plan.SkippedFiles, Is.Empty);
            Assert.That(plan.CoversAllFiles, Is.True);
            Assert.That(
                plan.Warning,
                Is.EqualTo(new LocalizedText(TextCodes.NameMismatch, ("category", "Music"), ("count", "1"))));
        }

        [TestCase(2, "2")]
        [TestCase(21, "21")]
        [TestCase(111, "111")]
        public void Build_PreserveStructureMismatch_PassesFileCountAsArgument_Test(int count, string countArg) {
            TorrentBuilder builder = Album("Various Artists – Hits");
            for(int i = 1; i <= count; i++) {
                builder = builder.WithFile($"Various Artists – Hits/{i:000}.flac", TorrentBuilder.MiB);
            }

            PlacementPlan plan = PlacementPlanBuilder.Build(
                builder.Build(),
                Music with { NameMismatchPolicy = NameMismatchPolicy.PreserveStructure },
                Settings);

            Assert.That(
                plan.Warning,
                Is.EqualTo(new LocalizedText(TextCodes.NameMismatch, ("category", "Music"), ("count", countArg))));
        }

        [Test]
        public void Build_MatchEachFileWithPreserveStructure_WarnsAboutMismatchedFilesOnly_Test() {
            TorrentDto torrent = Album("Collection")
                .WithFile("Collection/Pink Floyd - The Wall (1979)/01.flac", 31 * TorrentBuilder.MiB)
                .WithFile("Collection/Unknown/02.flac", 28 * TorrentBuilder.MiB)
                .Build();
            Category category = Music with {
                NamePattern = @"^Collection/(?<artist>.+?) - (?<album>.+?) \((?<year>[0-9]{4})\)/",
                MatchEachFile = true,
                NameMismatchPolicy = NameMismatchPolicy.PreserveStructure
            };

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, category, Settings);

            Assert.That(
                plan.Files.Select(f => f.Destination),
                Is.EqualTo(new[] { "Music/Pink Floyd/1979 - The Wall/Pink Floyd - The Wall (1979)/01.flac", "Music/Collection/Unknown/02.flac" }));
            Assert.That(
                plan.Warning,
                Is.EqualTo(new LocalizedText(TextCodes.NameMismatch, ("category", "Music"), ("count", "1"))));
        }

        [Test]
        public void Build_SeriesFolderWithoutSeason_PlacesItInsideShowFolderAndWarns_Test() {
            TorrentDto torrent = TorrentBuilder.Create("[1968 - 1972] Columbo")
                .In("/downloads")
                .WithFile("[1968 - 1972] Columbo/[1968 - 1971] Pilots/01 Prescription Murder.mkv", 8 * TorrentBuilder.GiB)
                .WithFile("[1968 - 1972] Columbo/[1971 - 1972] Season 01/01 Murder by the Book.mkv", 6 * TorrentBuilder.GiB)
                .WithFile("[1968 - 1972] Columbo/[1972 - 1973] Season 02/01 Etude in Black.mkv", 7 * TorrentBuilder.GiB)
                .Build();
            Category series = Settings.Categories.Single(c => c.Name == "TV Shows") with { Destination = "Series" };

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, series, Settings);

            Assert.That(
                plan.Files.Select(f => f.Destination),
                Is.EqualTo(new[] {
                    "Series/Columbo/[1968 - 1971] Pilots/01 Prescription Murder.mkv",
                    "Series/Columbo/Season 01/01 Murder by the Book.mkv",
                    "Series/Columbo/Season 02/01 Etude in Black.mkv"
                }));
            Assert.That(plan.CoversAllFiles, Is.True);
            Assert.That(
                plan.Warning,
                Is.EqualTo(new LocalizedText(TextCodes.NameMismatch, ("category", "TV Shows"), ("count", "1"))));
        }

        [Test]
        public void Build_SingleFileSeriesWithoutSeason_PlacesFileInDestinationRootAndWarns_Test() {
            TorrentDto torrent = TorrentBuilder.Create("Sicario.2015.1080p.mkv")
                .In("/downloads")
                .WithFile("Sicario.2015.1080p.mkv", 12 * TorrentBuilder.GiB)
                .Build();
            Category series = Settings.Categories.Single(c => c.Name == "TV Shows") with { Destination = "Series" };

            PlacementPlan plan = PlacementPlanBuilder.Build(torrent, series, Settings);

            Assert.That(plan.Files.Select(f => f.Destination), Is.EqualTo(new[] { "Series/Sicario.2015.1080p.mkv" }));
            Assert.That(
                plan.Warning,
                Is.EqualTo(new LocalizedText(TextCodes.NameMismatch, ("category", "TV Shows"), ("count", "1"))));
        }

        static TorrentDto SeasonRangePack() {
            return TorrentBuilder.Create("Columbo.S01-S10.1080p")
                .In("/downloads")
                .WithFile("Columbo.S01-S10.1080p/Pilots/01 Prescription Murder.mkv", 8 * TorrentBuilder.GiB)
                .WithFile("Columbo.S01-S10.1080p/Season 01/01 Murder by the Book.mkv", 6 * TorrentBuilder.GiB)
                .WithFile("Columbo.S01-S10.1080p/Season 02/01 Etude in Black.mkv", 7 * TorrentBuilder.GiB)
                .Build();
        }

        [Test]
        public void Build_SeasonRangeInTorrentName_KeepsPilotsOutOfFirstSeason_Test() {
            Category series = Settings.Categories.Single(c => c.Name == "TV Shows") with { Destination = "Series" };

            PlacementPlan plan = PlacementPlanBuilder.Build(SeasonRangePack(), series, Settings);

            Assert.That(
                plan.Files.Select(f => f.Destination),
                Is.EqualTo(new[] {
                    "Series/Columbo/Pilots/01 Prescription Murder.mkv",
                    "Series/Columbo/Season 01/01 Murder by the Book.mkv",
                    "Series/Columbo/Season 02/01 Etude in Black.mkv"
                }));
            Assert.That(
                plan.Warning,
                Is.EqualTo(new LocalizedText(TextCodes.NameMismatch, ("category", "TV Shows"), ("count", "1"))));
        }

        [Test]
        public void Build_SeasonRangeInTorrentNameWithSkip_SkipsPilots_Test() {
            Category series = Settings.Categories.Single(c => c.Name == "TV Shows") with {
                Destination = "Series",
                NameMismatchPolicy = NameMismatchPolicy.Skip
            };

            PlacementPlan plan = PlacementPlanBuilder.Build(SeasonRangePack(), series, Settings);

            Assert.That(plan.Files.Count, Is.EqualTo(2));
            Assert.That(
                plan.SkippedFiles.Select(s => s.Path),
                Is.EqualTo(new[] { "Columbo.S01-S10.1080p/Pilots/01 Prescription Murder.mkv" }));
        }

        [Test]
        public void Build_NonTemplateLayout_HasNoWarning_Test() {
            Assert.That(PlacementPlanBuilder.Build(Movie().Build(), Movies, Settings).Warning, Is.Null);
        }
    }
}
