# Changelog

All notable changes are listed here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow [Semantic Versioning](https://semver.org/).

## [Unreleased]

### Fixed

- Cleanup rechecks the current torrent and both copies before each removal request. Approval applies only to the reviewed plan, including its operation and cleanup settings.
- The approval API requires the plan version from the placement response. Bulk approval takes a map from placement ID to plan version.
- Rollback rechecks each source before deleting its library copy and works after a torrent is removed if its download remains intact.
- Placement waits for Transmission verification and can recover a missing temporary file from an unchanged source. Download details show missing files and stop polling plans that were removed.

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
