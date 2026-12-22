# Changelog

All notable changes are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Changed

- The TV show preset now places files without a season number, with a warning, instead of skipping them. A torrent with no season numbers at all no longer goes to Needs attention, and in Automatic mode it is placed right away. Saved categories keep their setting, and files already placed stay where they are.
- The warning about names that don't fit the path template now says that the files kept their original folders.

### Fixed

- Ranges of years (`[1971 - 1972] Season 01`, `Columbo 1971-1978`) and a year in brackets at the start of a name are no longer used as part of the show title, so all seasons of a show go into one folder.
- If the names contain no show title, such as `[1923] S01`, the folder is named after the whole torrent.
- A range of seasons in a torrent name (`S01-S10`) is no longer read as season 1, so pilots and specials don't end up in `Season 01`.
- A show title no longer ends with an open bracket: `Columbo (Season 1)` gives `Columbo`, not `Columbo (`.
- With **Place, keeping the original folders** (formerly **Place as in the torrent**), files without a season number, such as pilots and specials, go into a folder named after the show, under their original subfolder. If episode file names carry a different title than the torrent, that folder can differ from the one with the seasons.
- Stowage no longer creates a category's destination folder. If the folder is missing, for example because of a typo in the path, the placement fails with a message instead of filling a new folder. Folders inside it are still created.
- The folder status in a category and in settings refers to the path in the field and is refreshed after saving. Copy categories are no longer marked as broken because of hardlinks, and an empty download folder is no longer shown as an error.
- Lost connection to the Stowage server or to Transmission is shown in a banner. The Getting started card no longer comes back when Transmission is unavailable. After a change of the Transmission address, user or password, the connection is checked right away.
- Details show when a torrent will not be removed from Transmission because some files were not placed. Postponed removals are visible in the list.
- Removing a torrent after placement repeats every safety check on each attempt, compares the torrent's current folder and files with the placement, and identifies the torrent by hash.
- Changing a category's operation (for example, from Move to Hardlink) requires approving the plan again.
- Rollback works for torrents already removed from Transmission and checks each source again before deleting its library copy.
- Approve and Retry are cancelled with a warning while the torrent is incomplete or being verified in Transmission. Torrent names follow renames in Transmission. Details of a removed download no longer show repeated errors.

## [0.2.0] - 2026-12-03

### Added

- Login attempts are logged with the client address (`Failed login from <ip>`), so fail2ban or CrowdSec can act on them.
- Language switch in the header and on the login page: English or Russian. The choice is kept in the browser.
- [Glossary](docs/glossary.md) of English and Russian terms.

### Changed

- Console log entries are written on one line with a UTC timestamp.
- The interface is in English by default.
- Log messages, the `plan` command and the container start errors are in English.
- Default categories and rules have English names (`TV Shows`, `Movies`, `Music`, `Books`). Existing settings are not renamed.
- API errors, journal entries and plan reasons carry a text code with arguments, so the interface shows them in the chosen language. Journal entries written by 0.1.0 are shown as they were stored.
- Journal search finds entries by words in the chosen language, including the text of a nested error.
- The README explains how to protect Stowage when it is reachable from outside: a VPN, or a reverse proxy with its own authentication or fail2ban.

## [0.1.0] - 2026-12-03

First public release. It works end to end and has been tested on real Transmission 4.0 and 4.1, but has not seen much use yet.

### Added

- Classification of finished Transmission downloads into categories by label, tracker, name pattern and file types, with default categories for TV shows, movies, music and books.
- Planning of the destination path per file: keep the torrent layout, flatten, or a path template with tokens and regex groups.
- Hardlink, copy and move, with staged files, fingerprint checks, no overwrites, resume after a restart, and rollback.
- Dry-run, approval and automatic modes; cleanup of torrents from Transmission by seed time, ratio or right away.
- Web UI: downloads with details and actions, categories with presets and plan preview, rules with a test against current downloads, journal, settings with export and import, diagnostics.
- `plan` command that prints the plans without changing anything.
- Docker image for `amd64` and `arm64` with PUID/PGID, `GET /api/health` and a Docker health check; the version is shown in the UI.
