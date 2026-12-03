import type {
    Category,
    ClassificationRule,
    JournalEntry,
    JournalLevel,
    PlacementFileState,
    PlacementStatus,
    PlacementCommandKind,
    SkippedFile,
    StowageSettings,
} from "../src/api/types";
import { bluRayPattern, episodePattern } from "../src/texts/knownPatterns";
import { templatePresets } from "../src/texts/templatePresets";
import { fileForms, plural } from "../src/utils/plural";

const GiB = 1024 ** 3;
const MiB = 1024 ** 2;

export function guid(n: number): string {
    return `00000000-0000-4000-8000-${String(n).padStart(12, "0")}`;
}

export const videoExtensions = [
    "mkv",
    "mp4",
    "avi",
    "mov",
    "m4v",
    "webm",
    "m2ts",
    "ts",
    "mpg",
    "mpeg",
    "wmv",
];
const audioExtensions = ["flac", "mp3", "m4a", "aac", "wav", "ogg", "opus", "ape", "alac", "wma"];
const bookExtensions = ["epub", "fb2", "mobi", "azw3", "djvu", "pdf"];
const installerExtensions = ["exe", "msi", "msix", "dmg", "pkg", "deb", "rpm", "appimage"];
const switchExtensions = ["nsp", "nsz", "xci", "xcz"];

export const seriesId = "2cb9e854-07db-4a67-9a51-590cc4cbef8b";
export const moviesId = "dbc26002-8e00-4c97-9804-6b4b8fd5246d";
export const musicId = "61a81e40-c541-46ae-b3e2-7e299860aca7";
export const booksId = "1ae01c42-4a0f-4f1d-9786-6dd9fd95c095";
export const programsId = "6eb979ef-8d61-443e-b709-3f39ae22e956";
export const switchId = "0947f8f9-dd6a-4f65-a3aa-dec2f22a9407";

const cleanupNever = { kind: "Never", seedDays: null, ratio: null } as const;

function category(
    id: string,
    name: string,
    destination: string,
    layout: Category["layout"],
    template: string,
    includeExtensions: string[],
    skipExtras: boolean,
    templateFields: Partial<Category> = {}
): Category {
    return {
        id,
        name,
        destination,
        layout,
        template,
        namePattern: "",
        matchEachFile: false,
        keepSubfolders: false,
        nameMismatchPolicy: "Skip",
        action: "Hardlink",
        collisionPolicy: "Fail",
        includeExtensions,
        skipExtras,
        minFileSizeMiB: 0,
        cleanup: null,
        ...templateFields,
    };
}

function rule(
    id: string,
    name: string,
    categoryId: string,
    part: Partial<ClassificationRule>
): ClassificationRule {
    return {
        id,
        name,
        enabled: true,
        categoryId,
        labels: [],
        trackerDomain: "",
        namePattern: "",
        extensions: [],
        minExtensionSharePercent: part.extensions && part.extensions.length > 0 ? 80 : 0,
        maxMatchingFiles: null,
        ...part,
    };
}

export function createSettings(): StowageSettings {
    const musicPreset = templatePresets.find(preset => preset.name === "Музыка")!.fields;
    const categories: Category[] = [
        category(
            seriesId,
            "Сериалы",
            "VIDEO/Series",
            "Template",
            "{title}/Season {season:00}",
            [],
            true
        ),
        category(moviesId, "Фильмы", "VIDEO/Movies", "PreserveStructure", "", [], true),
        category(
            musicId,
            "Музыка",
            "Music",
            "Template",
            musicPreset.template,
            [],
            false,
            musicPreset
        ),
        category(booksId, "Книги", "Books", "PreserveStructure", "", [], false),
        category(programsId, "Программы", "Soft", "PreserveStructure", "", [], false),
        category(
            switchId,
            "Nintendo Switch",
            "Games/ownfoil",
            "Flatten",
            "",
            switchExtensions,
            false
        ),
    ];
    return {
        revision: 1,
        transmission: {
            url: "http://192.168.1.10:9091/transmission/rpc",
            user: "",
            password: "",
        },
        mode: "DryRun",
        pathMapping: {
            transmissionDownloadDir: "/downloads",
            librarySourceDir: "VIDEO/Downloads",
        },
        pollIntervalSeconds: 60,
        defaultCleanup: { ...cleanupNever },
        retentionDays: 90,
        categories,
        rules: [
            rule("c15dfbfa-dbda-47d6-b451-e08ae2352a8d", "Метка series", seriesId, {
                labels: ["series"],
            }),
            rule("053d9cfe-c259-437e-a10e-030c12053786", "Метка movies", moviesId, {
                labels: ["movies"],
            }),
            rule("b7efd771-63da-4107-a305-edfa87937ae4", "Метка music", musicId, {
                labels: ["music"],
            }),
            rule("4d940d5a-96ba-4d3b-afa1-567d2480501d", "Метка books", booksId, {
                labels: ["books"],
            }),
            rule("7656a3e8-0db1-4628-92fa-cb2888b49968", "Метка switch", switchId, {
                labels: ["switch"],
            }),
            rule("d9cf01af-4c2b-4ef5-925e-c20ae98b47e6", "Метка installers", programsId, {
                labels: ["installers"],
            }),
            rule("f2aa0c9e-4b46-4eea-9c28-9d8fb4742043", "Образы Switch", switchId, {
                extensions: switchExtensions,
            }),
            rule("abbce55e-413b-4c16-8379-2d295e6375db", "Музыка", musicId, {
                extensions: audioExtensions,
            }),
            rule("4ccfa97f-f6ff-4a51-83bf-0e89083c95dd", "Книги", booksId, {
                extensions: bookExtensions,
            }),
            rule("5629aeca-8512-4ff7-87ce-9140b41254f7", "Установщики", programsId, {
                extensions: installerExtensions,
            }),
            rule("2ce29baa-73ca-4ec2-abdb-6d7566239d2a", "Сериал по номеру сезона", seriesId, {
                extensions: videoExtensions,
                namePattern: episodePattern,
            }),
            rule("a4d59ac4-749c-4b52-a587-496876e49aaf", "Blu-ray", moviesId, {
                namePattern: bluRayPattern,
            }),
            rule("1e53eba5-ccf0-405b-840f-abc31aad3e74", "Фильм — один видеофайл", moviesId, {
                extensions: videoExtensions,
                maxMatchingFiles: 1,
            }),
        ],
    };
}

export interface MockFile {
    path: string;
    length: number;
}

export interface MockPlacement {
    id: string;
    torrentName: string;
    labels: string[];
    tracker: string;
    status: PlacementStatus;
    categoryId: string | null;
    reason: string;
    error: string | null;
    destinationRoot: string;
    files: MockFile[];
    fileState: PlacementFileState;
    skippedFiles: SkippedFile[];
    sourceRemoved: boolean;
    queuedCommand: PlacementCommandKind | null;
    updatedAt: string;
    manualCategory: boolean;
}

const ruleReason = (name: string): string => `Правило «${name}»`;

function episodes(base: string, count: number, size: number, seasonLabel: string): MockFile[] {
    return Array.from({ length: count }, (_, i) => ({
        path: `${base}/${base.split(".S")[0]}.${seasonLabel}E${String(i + 1).padStart(2, "0")}.1080p.WEB-DL.mkv`,
        length: Math.round(size * (0.95 + ((i * 7) % 10) / 100)),
    }));
}

function tracks(base: string, titles: string[], ext: string, size: number): MockFile[] {
    return titles.map((title, i) => ({
        path: `${base}/${String(i + 1).padStart(2, "0")} - ${title}.${ext}`,
        length: Math.round(size * (0.9 + ((i * 3) % 7) / 40)),
    }));
}

function minutesAgo(minutes: number): string {
    return new Date(Date.now() - minutes * 60000).toISOString();
}

function placement(
    n: number,
    part: Partial<MockPlacement> & Pick<MockPlacement, "torrentName" | "files" | "status">
): MockPlacement {
    return {
        id: guid(1000 + n),
        labels: [],
        tracker: "tracker.example.org",
        categoryId: null,
        reason: "Ни одно правило не подошло",
        error: part.status === "Unclassified" ? "Ни одно правило не подошло" : null,
        destinationRoot: "",
        fileState: "Pending",
        skippedFiles: [],
        sourceRemoved: false,
        queuedCommand: null,
        updatedAt: minutesAgo(n * 7),
        manualCategory: false,
        ...part,
    };
}

export function createPlacements(): MockPlacement[] {
    const series = (
        name: string,
        folder: string,
        count: number,
        size: number,
        season: string,
        n: number,
        status: PlacementStatus,
        state: PlacementFileState,
        extra: Partial<MockPlacement> = {}
    ): MockPlacement =>
        placement(n, {
            torrentName: name,
            labels: ["series"],
            files: episodes(name, count, size, season),
            status,
            fileState: state,
            categoryId: seriesId,
            reason: ruleReason("Метка series"),
            destinationRoot: `VIDEO/Series/${folder}`,
            ...extra,
        });

    return [
        series(
            "Severance.S02.1080p.WEB-DL",
            "Severance/Season 02",
            10,
            3.1 * GiB,
            "S02",
            1,
            "Planned",
            "Pending"
        ),
        series(
            "Slow.Horses.S04.2160p.ATVP.WEB-DL",
            "Slow Horses/Season 04",
            6,
            7.4 * GiB,
            "S04",
            2,
            "Planned",
            "Pending"
        ),
        series(
            "Andor.S02.1080p.DSNP.WEB-DL",
            "Andor/Season 02",
            12,
            2.8 * GiB,
            "S02",
            3,
            "Done",
            "Installed"
        ),
        series(
            "The.Bear.S03.720p.WEB-DL",
            "The Bear/Season 03",
            10,
            1.2 * GiB,
            "S03",
            4,
            "Done",
            "Installed"
        ),
        series(
            "Fallout.S01.1080p.AMZN.WEB-DL",
            "Fallout/Season 01",
            8,
            3.6 * GiB,
            "S01",
            5,
            "Applying",
            "Staged",
            { queuedCommand: "Approve" }
        ),
        series(
            "Breaking.Bad.S05.1080p.BluRay",
            "Breaking Bad/Season 05",
            16,
            2.2 * GiB,
            "S05",
            6,
            "RolledBack",
            "RolledBack"
        ),
        placement(7, {
            torrentName: "Iron Maiden - Powerslave (1984) [FLAC]",
            labels: ["music"],
            files: [
                ...tracks(
                    "Iron Maiden - Powerslave (1984) [FLAC]",
                    [
                        "Aces High",
                        "2 Minutes to Midnight",
                        "Losfer Words",
                        "Flash of the Blade",
                        "The Duellists",
                        "Back in the Village",
                        "Powerslave",
                        "Rime of the Ancient Mariner",
                    ],
                    "flac",
                    38 * MiB
                ),
                {
                    path: "Iron Maiden - Powerslave (1984) [FLAC]/Powerslave.cue",
                    length: 3 * 1024,
                },
            ],
            skippedFiles: [
                {
                    path: "Iron Maiden - Powerslave (1984) [FLAC]/folder.jpg",
                    reason: "Extra",
                    detail: null,
                },
            ],
            status: "Done",
            fileState: "Installed",
            categoryId: musicId,
            reason: ruleReason("Метка music"),
            destinationRoot: "Music/Iron Maiden - Powerslave (1984) [FLAC]",
        }),
        placement(8, {
            torrentName: "Judas Priest - Screaming for Vengeance (1982) [FLAC]",
            files: tracks(
                "Judas Priest - Screaming for Vengeance (1982) [FLAC]",
                [
                    "The Hellion",
                    "Electric Eye",
                    "Riding on the Wind",
                    "Bloodstone",
                    "Take These Chains",
                    "Pain and Pleasure",
                    "Screaming for Vengeance",
                    "You've Got Another Thing Comin'",
                    "Fever",
                    "Devil's Child",
                ],
                "flac",
                33 * MiB
            ),
            status: "Planned",
            categoryId: musicId,
            reason: ruleReason("Музыка"),
            destinationRoot: "Music/Judas Priest - Screaming for Vengeance (1982) [FLAC]",
        }),
        placement(9, {
            torrentName: "Black Sabbath - Heaven and Hell (1980) [FLAC]",
            labels: ["music"],
            files: tracks(
                "Black Sabbath - Heaven and Hell (1980) [FLAC]",
                [
                    "Neon Knights",
                    "Children of the Sea",
                    "Lady Evil",
                    "Heaven and Hell",
                    "Wishing Well",
                    "Die Young",
                    "Walk Away",
                    "Lonely Is the Word",
                ],
                "flac",
                36 * MiB
            ),
            status: "Failed",
            fileState: "Staged",
            categoryId: musicId,
            reason: ruleReason("Метка music"),
            error: "Не удалось создать жёсткую ссылку: папка категории и папка загрузок на разных файловых системах. Выберите для категории действие «Копия».",
            destinationRoot: "Music/Black Sabbath - Heaven and Hell (1980) [FLAC]",
        }),
        placement(10, {
            torrentName: "Dune.Part.Two.2024.2160p.UHD.BluRay.mkv",
            labels: ["movies"],
            files: [
                {
                    path: "Dune.Part.Two.2024.2160p.UHD.BluRay.mkv",
                    length: 58.3 * GiB,
                },
            ],
            status: "Failed",
            categoryId: moviesId,
            reason: ruleReason("Метка movies"),
            error: "Путь уже занят: VIDEO/Movies/Dune Part Two/Dune.Part.Two.2024.2160p.UHD.BluRay.mkv. Смените политику «Если путь занят» в категории или уберите файл вручную.",
            destinationRoot: "VIDEO/Movies/Dune Part Two",
        }),
        placement(11, {
            torrentName: "Oppenheimer.2023.1080p.BluRay.x265.mkv",
            labels: ["movies"],
            files: [
                {
                    path: "Oppenheimer.2023.1080p.BluRay.x265.mkv",
                    length: 14.8 * GiB,
                },
            ],
            status: "Done",
            fileState: "Installed",
            categoryId: moviesId,
            reason: ruleReason("Метка movies"),
            destinationRoot: "VIDEO/Movies/Oppenheimer",
        }),
        placement(12, {
            torrentName: "Top.Gun.Maverick.2022.1080p.WEB-DL",
            files: [
                {
                    path: "Top.Gun.Maverick.2022.1080p.WEB-DL/Top.Gun.Maverick.2022.1080p.WEB-DL.mkv",
                    length: 11.9 * GiB,
                },
                {
                    path: "Top.Gun.Maverick.2022.1080p.WEB-DL/Sample/sample.mkv",
                    length: 48 * MiB,
                },
                {
                    path: "Top.Gun.Maverick.2022.1080p.WEB-DL/Top.Gun.Maverick.nfo",
                    length: 4 * 1024,
                },
            ],
            skippedFiles: [
                {
                    path: "Top.Gun.Maverick.2022.1080p.WEB-DL/Sample/sample.mkv",
                    reason: "Extra",
                    detail: null,
                },
                {
                    path: "Top.Gun.Maverick.2022.1080p.WEB-DL/Top.Gun.Maverick.nfo",
                    reason: "Extra",
                    detail: null,
                },
            ],
            status: "Planned",
            categoryId: moviesId,
            reason: ruleReason("Фильм — один видеофайл"),
            destinationRoot: "VIDEO/Movies/Top Gun Maverick",
        }),
        placement(13, {
            torrentName: "Blade.Runner.2049.2017.1080p.BluRay.BDMV",
            files: [
                {
                    path: "Blade.Runner.2049/BDMV/STREAM/00000.m2ts",
                    length: 31.2 * GiB,
                },
                {
                    path: "Blade.Runner.2049/BDMV/STREAM/00001.m2ts",
                    length: 1.1 * GiB,
                },
            ],
            status: "Unclassified",
        }),
        placement(14, {
            torrentName: "The.Legend.of.Zelda.Tears.of.the.Kingdom.NSP",
            labels: ["games"],
            files: [
                {
                    path: "The.Legend.of.Zelda.Tears.of.the.Kingdom.[0100F2C0115B6000].nsp",
                    length: 16.3 * GiB,
                },
            ],
            status: "Planned",
            categoryId: switchId,
            reason: ruleReason("Метка switch"),
            destinationRoot: "Games/ownfoil",
        }),
        placement(15, {
            torrentName: "Metroid.Dread.[010093801237C000].NSZ",
            files: [
                {
                    path: "Metroid.Dread.[010093801237C000].nsz",
                    length: 2.4 * GiB,
                },
            ],
            status: "Done",
            fileState: "Installed",
            categoryId: switchId,
            reason: ruleReason("Образы Switch"),
            destinationRoot: "Games/ownfoil",
        }),
        placement(16, {
            torrentName: "Clean.Code.Robert.C.Martin.epub",
            labels: ["books"],
            files: [{ path: "Clean.Code.Robert.C.Martin.epub", length: 6.1 * MiB }],
            status: "Done",
            fileState: "Installed",
            categoryId: booksId,
            reason: ruleReason("Метка books"),
            destinationRoot: "Books/Clean.Code.Robert.C.Martin",
        }),
        placement(17, {
            torrentName: "The.Pragmatic.Programmer.20th.Anniversary.pdf",
            files: [
                {
                    path: "The.Pragmatic.Programmer.20th.Anniversary.pdf",
                    length: 14.2 * MiB,
                },
            ],
            status: "Planned",
            categoryId: booksId,
            reason: ruleReason("Книги"),
            destinationRoot: "Books/The.Pragmatic.Programmer.20th.Anniversary",
        }),
        placement(18, {
            torrentName: "Сборник разного",
            files: [
                { path: "Сборник разного/архив1.zip", length: 1.4 * GiB },
                { path: "Сборник разного/заметки.docx", length: 88 * 1024 },
                { path: "Сборник разного/фото.rar", length: 620 * MiB },
            ],
            status: "Unclassified",
        }),
        placement(19, {
            torrentName: "Blender-4.2.3-windows-x64.msi",
            labels: ["installers"],
            files: [{ path: "Blender-4.2.3-windows-x64.msi", length: 351 * MiB }],
            status: "Planned",
            categoryId: programsId,
            reason: ruleReason("Метка installers"),
            destinationRoot: "Soft/Blender-4.2.3-windows-x64",
        }),
        placement(20, {
            torrentName: "Ghost.in.the.Shell.1995.1080p.BluRay.mkv",
            files: [
                {
                    path: "Ghost.in.the.Shell.1995.1080p.BluRay.mkv",
                    length: 9.7 * GiB,
                },
            ],
            status: "Ignored",
            categoryId: moviesId,
            reason: "Пропущено вручную",
        }),
        placement(21, {
            torrentName: "Tenet.2020.1080p.BluRay.mkv",
            labels: ["movies"],
            files: [{ path: "Tenet.2020.1080p.BluRay.mkv", length: 12.4 * GiB }],
            status: "CleaningSource",
            fileState: "Installed",
            categoryId: moviesId,
            reason: ruleReason("Метка movies"),
            destinationRoot: "VIDEO/Movies/Tenet",
        }),
        placement(22, {
            torrentName: "Alien.1979.Directors.Cut.1080p.mkv",
            labels: ["movies"],
            files: [
                {
                    path: "Alien.1979.Directors.Cut.1080p.mkv",
                    length: 10.1 * GiB,
                },
            ],
            status: "RollingBack",
            fileState: "Installed",
            categoryId: moviesId,
            reason: ruleReason("Метка movies"),
            destinationRoot: "VIDEO/Movies/Alien",
            queuedCommand: "Rollback",
        }),
        placement(23, {
            torrentName: "Mercyful Fate - Melissa (1983)",
            files: tracks(
                "Mercyful Fate - Melissa (1983)",
                [
                    "Evil",
                    "Curse of the Pharaohs",
                    "Into the Coven",
                    "At the Sound of the Demon Bell",
                    "Black Funeral",
                    "Satan's Fall",
                    "Melissa",
                ],
                "mp3",
                11 * MiB
            ),
            status: "Unclassified",
        }),
        placement(24, {
            torrentName: "Foundation.S02.1080p.ATVP.WEB-DL",
            files: episodes("Foundation.S02.1080p.ATVP.WEB-DL", 10, 2.9 * GiB, "S02"),
            status: "Unclassified",
        }),
        placement(25, {
            torrentName: "Radiohead - OK Computer (1997) [MP3 320]",
            labels: ["music"],
            files: tracks(
                "Radiohead - OK Computer (1997) [MP3 320]",
                [
                    "Airbag",
                    "Paranoid Android",
                    "Subterranean Homesick Alien",
                    "Exit Music",
                    "Let Down",
                    "Karma Police",
                ],
                "mp3",
                11 * MiB
            ),
            status: "Done",
            fileState: "Installed",
            categoryId: musicId,
            reason: ruleReason("Метка music"),
            destinationRoot: "Music/Radiohead - OK Computer (1997) [MP3 320]",
        }),
    ];
}

export function createJournal(placements: MockPlacement[]): JournalEntry[] {
    const entries: JournalEntry[] = [];
    let counter = 0;
    const add = (
        level: JournalLevel,
        message: string,
        p: MockPlacement | null,
        minutes: number
    ): void => {
        counter++;
        entries.push({
            id: guid(5000 + counter),
            time: minutesAgo(minutes),
            level,
            placementId: p?.id ?? null,
            torrentName: p?.torrentName ?? "",
            message,
        });
    };
    placements.forEach((p, index) => {
        add("Info", `Раздача обнаружена: ${p.torrentName}`, p, 200 + index * 11);
        if (p.status === "Unclassified") {
            add(
                "Warning",
                "Ни одно правило не подошло, нужен ручной выбор категории",
                p,
                190 + index * 11
            );
        } else {
            add(
                "Info",
                `Построен план: ${plural(p.files.length, fileForms)}. ${p.reason}`,
                p,
                190 + index * 11
            );
        }
        if (p.status === "Done") {
            add(
                "Info",
                `Раскладка завершена: ${plural(p.files.length, fileForms)} в ${p.destinationRoot}`,
                p,
                20 + index * 3
            );
        }
        if (p.status === "Failed" && p.error) {
            add("Error", p.error, p, 15 + index);
        }
    });
    add("Info", "Проверка завершена: новых раздач нет", null, 2);
    return entries.sort((a, b) => b.time.localeCompare(a.time));
}
