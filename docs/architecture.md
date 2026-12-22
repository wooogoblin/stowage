# Architecture

Stowage is one process: an ASP.NET Core host that serves the API and the built UI, and runs a background worker. State lives in SQLite under `/state`. The library is the `/data` volume. Terms are listed in the [glossary](glossary.md).

```
Transmission RPC ──► ScanProcessor ──► PlacementProcessor ──► PlacementExecutor ──► /data
                          ▲                    │
     UI / API ──► PlacementCommandQueue        └──► journal, placements (SQLite)
```

## Projects

- **`Stowage.Core`** holds the domain and depends on nothing but logging and options abstractions. It talks to the outside world only through interfaces:
  - `ITransmissionClient`;
  - `ILibraryFileSystem`;
  - `IPlacementRepository`, `ISettingsRepository`, `IJournalRepository`.

  Inside the domain there are no interfaces. Every boundary interface has a real implementation in `Stowage.Service` and a fake in the tests.
- **`Stowage.Service`** is the host: controllers, the EF Core context and repositories, the Transmission RPC client, the physical file system, the worker and the `plan` CLI command.
- **`web`** is the single-page UI. It talks only to `/api`.

## One pass

`StowageWorker` runs a pass every *poll interval*, or earlier when a command or "check now" arrives through `PlacementCommandQueue`. A pass (`ScanProcessor`):

1. reads all torrents from Transmission, then the settings;
2. executes queued user commands (approve, assign category, retry, ignore, roll back);
3. runs `PlacementProcessor` for every torrent, each in its own error boundary;
4. handles torrents that disappeared from Transmission;
5. deletes journal entries and finished placements older than the retention period.

A torrent is identified by hash plus the time it was added, so a torrent that is removed and added again starts over.

## From torrent to plan

- **Classification** (`TorrentClassifier`): the first enabled rule that matches picks the category. A rule can match on labels, tracker domain, a regex on the name or file paths, and the share of file types. No match means the placement is *Unclassified* and waits for a manual choice.
- **Planning** (`PlacementPlanBuilder`) turns the torrent and the category into a list of `source → destination` pairs and a list of skipped files with reasons. The category decides the layout:
  - keep the torrent layout;
  - flatten;
  - a path template. Tokens come from built-in parsers (`{title}`, `{season}`) and from named groups of the category's regex. If a name doesn't match, the file is either skipped or kept in the torrent layout with a warning, depending on the category. In the second case, if only the season is missing and `{title}` is a parent folder in the template, the file goes into the title's folder under its original subfolder. The title is parsed per file, so it can differ from the title of the seasons.

  Plans are pure functions of torrent and settings. They are rebuilt on every pass until a placement is applied, so a fixed rule or template takes effect without a manual retry.

## Placement states

```
Unclassified ──► Planned ──► Applying ──► Done ──► CleaningSource ──► Done (source removed)
                   │             │          │
                   ▼             ▼          ▼
                Ignored        Failed   RollingBack ──► RolledBack
```

Which user actions are available in which state and mode is decided in one place, `PlacementActions`. Both the API and the command processor use it.

## Applying files safely

`PlacementExecutor` handles files one by one. For each file it:

1. checks the source fingerprint (length and modification time) against the plan;
2. hardlinks or copies the source into a temporary `.stowage-<id>.part` file next to the destination;
3. compares fingerprints of the source and the temporary file;
4. records the file as *Staged* in the database;
5. renames the temporary file to the destination without overwriting;
6. records the file as *Installed*.

The category's destination folder must already exist. If it is missing, the placement fails and nothing is created: a missing folder usually means a typo in the path or an unmounted disk. Folders inside it are created as needed.

After a crash, *Staged* files are finished from their fingerprints. When all files are done, the destination folders are flushed to disk.

Every path is resolved under the library root, and each segment is checked against symlinks and escapes from the root.

Rollback deletes only files whose fingerprint still matches. It refuses to run when the source is gone, because the library copy would then be the only one.

Removing a torrent from Transmission (*cleanup*) needs all of the following:
- the mode allows changes;
- the plan covers every file of the torrent;
- every file is installed and verified;
- the torrent's current folder and file list in Transmission still match the placement;
- every torrent in Transmission was read, and no other torrent uses the same source files;
- the category's cleanup policy is due: right away, after N days of seeding or after a ratio.

These checks run again before every retry. When one fails, the placement returns to *Done* with the reason as its error. If the torrent then disappears from Transmission, the source files are checked, and *source removed* is set only when none are left.

## Settings

Settings are a single JSON document with a revision number. Categories, rules and general options are saved, exported and imported together. A save with a stale revision is rejected (HTTP 409), so two browser tabs can't overwrite each other. `StowageSettingsValidator` checks the whole document and returns field-level errors.

## API and security

- **Thin controllers.** Controllers only call facades in `Stowage.Core.Facades`. Validation errors become HTTP 400 with field paths.
- **Login.** Authentication uses one admin password from `STOWAGE_ADMIN_PASSWORD` and a cookie (`HttpOnly`, `SameSite=Strict`, 30 days, sliding). Login is limited to 5 attempts per minute per IP.
- **CSRF.** Every non-GET request to `/api` must carry `X-Stowage-Request: 1`.
- **Headers.** Responses carry a strict CSP and the usual security headers.
- **Transmission password.** It is never returned by the API and is left out of exports.
- **Health.** `GET /api/health` is the only anonymous endpoint besides login. It reports status and version.

## Transmission

`TransmissionRpcClient` supports both RPC dialects:
- the classic `torrent-get` API of Transmission 4.0;
- JSON-RPC 2.0 of Transmission 4.1.

The client detects the dialect on the first call and handles the session id handshake. If a torrent entry can't be parsed, only that torrent is skipped. Its placement is not treated as gone.

## Tests

- **Core.** Unit tests on fakes: in-memory file system, fake Transmission, in-memory repositories.
- **Service.** Tests run against a real temporary directory (hardlinks, cross-filesystem errors, permissions), SQLite, a fake HTTP handler for RPC, and `WebApplicationFactory` for the API.
- **UI.** vitest covers components. Playwright covers every page on a mock API that mirrors the real one.
- **Image.** The smoke test runs the image against real Transmission 4.0 and 4.1.
