# Contributing

## Layout

| Path | What |
|---|---|
| `src/Stowage.Core` | Domain: classification, planning, execution, processing, facades. No disk or network access. |
| `src/Stowage.Service` | ASP.NET Core host: controllers, EF Core SQLite, Transmission client, file system, worker, CLI |
| `tests/Stowage.Core.Tests`, `tests/Stowage.Service.Tests` | NUnit |
| `tests/smoke` | Smoke test of the Docker image against a real Transmission |
| `web` | Vue 3, TypeScript, Vite, Quasar, Pinia; vitest and Playwright |
| `docker/entrypoint.sh` | PUID/PGID handling in the image |

How the pieces fit together: [docs/architecture.md](docs/architecture.md).

## Build and test

You need the .NET 10 SDK, Node.js 22 and Google Chrome (for e2e).

```sh
dotnet test Stowage.sln
cd web && npm ci && npm run lint && npm run type-check && npm run test && npm run build
```

End-to-end UI tests run against a mock API on port 5174:

```sh
cd web && npm run e2e
```

They cover every page in three projects: desktop 1280×800, phone 390×844, and the dark theme (tests tagged `@visual` only). Each test starts from a clean mock and fails on a console error, a 5xx response or horizontal scrolling. `@visual` tests also check text contrast (at least 4.5:1). Without Chrome, run `npx playwright install chromium`: CI uses the bundled Chromium.

## Run locally

- Backend: `dotnet run --project src/Stowage.Service`. It listens on `http://localhost:5080`, keeps data in `.dev/`, and the password is `dev`.
- UI: `cd web && npm run dev`. It serves `http://127.0.0.1:5173` and proxies `/api` to port 5080.
- UI without a backend, on mock data: `cd web && npm run dev:mock`.

## Database migrations

```sh
dotnet tool restore
dotnet ef migrations add <Name> --project src/Stowage.Service --output-dir Storage/Migrations
```

## Docker image

```sh
docker build -t stowage:dev .
TRANSMISSION_TAG=4.1.4 STOWAGE_IMAGE=stowage:dev bash tests/smoke/run.sh
```

The smoke test needs Docker, `jq` and `curl`. It:
- creates a torrent in Transmission;
- configures Stowage through the API;
- waits until the torrent is hardlinked into the library;
- checks file owners, the health check, the `plan` command and a restart;
- checks that the container refuses to start without `PUID`.

## Code style

- C# follows `.editorconfig`, and CI runs `dotnet format --verify-no-changes`.
- Code has no comments and no `var`.
- Code, tests, test data, logs and comments are in English. Russian lives only in `web/src/i18n/ru.ts`, `README.ru.md` and `docs/glossary.md`, and in the tests of the Russian locale.
- Test methods are named `<Method>_<Scenario>_<Result>_Test`.
- Warnings are errors in CI (`-warnaserror`).
- The UI uses ESLint with Prettier: `npm run lint`.

## Pull requests

`main` is protected: every change goes through a pull request with green CI. Add a line to `CHANGELOG.md` under *Unreleased* if users will notice the change.

## CI

`.github/workflows/ci.yml` runs on pull requests, on pushes to `main` and on `v*` tags. Test counts appear in each job's summary.

| Job | What |
|---|---|
| `backend` | Format check, build with warnings as errors, `dotnet test` on Linux |
| `web` | Lint, type-check, vitest, build, Playwright e2e |
| `image` | `linux/amd64` image |
| `smoke` | `tests/smoke/run.sh` against Transmission 4.0.6 and 4.1.4 |
| `publish` | Skipped for pull requests. Builds `linux/amd64` and `linux/arm64` and pushes to `ghcr.io/wooogoblin/stowage`: `main` → `edge` and `sha-<commit>`, a tag → semver tags and `latest` |
| `release` | Tags only: a GitHub release with notes from `CHANGELOG.md` |

Dependabot opens weekly pull requests for NuGet, npm, GitHub Actions and Docker base images. For NuGet, npm and Docker it proposes only minor and patch versions. Major upgrades, such as a new .NET or Node release, are done by hand in their own pull request. The project stays on LTS releases (.NET 10, Node 22).

## Releasing

1. In `CHANGELOG.md`, rename *Unreleased* to `## [X.Y.Z] - YYYY-MM-DD` and merge that change.
2. Tag the merge commit and push the tag:

   ```sh
   git tag vX.Y.Z && git push origin vX.Y.Z
   ```

CI publishes the image and creates the GitHub release. A tag with a suffix (`v1.0.0-rc.1`) becomes a pre-release and does not move `latest`.
