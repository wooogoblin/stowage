# Stowage

[![ci](https://github.com/wooogoblin/stowage/actions/workflows/ci.yml/badge.svg)](https://github.com/wooogoblin/stowage/actions/workflows/ci.yml)
[![license](https://img.shields.io/github/license/wooogoblin/stowage)](LICENSE)

[Русская версия](README.ru.md)

Stowage files finished Transmission downloads into your media library. Each download is matched to a category by rules: labels, tracker, name pattern or file types. Stowage then plans where every file goes, for example `Movies/Dune Part Two (2024)/…` or `Series/Severance/Season 02/…`, and creates hardlinks there. Transmission keeps seeding the original files, and the library takes no extra space.

It runs as one Docker container with a web UI. It is built for a home server or NAS such as OpenMediaVault.

## Why not Sonarr, Radarr or Lidarr

The *arr apps search indexers and manage what to download. Stowage does none of that: it only files what Transmission has already finished, whatever you downloaded and however you got it. Use it if you add torrents by hand, if you need categories the *arr apps don't cover (books, games, software), or if you want a small tool you can check before it touches anything.

## What it does

- **Rules → categories.** The first matching rule picks the category. Defaults cover TV shows, movies, music and books.
- **Path templates.** A category can build folders from tokens such as `{title}`, `{season:00}` and `{year}`, or from named groups of your own regex.
- **Hardlink, copy or move.** Hardlink is the default and needs the downloads and the library on one filesystem. Copy works across disks. Move hardlinks the files and then removes the torrent with its data.
- **Safe by default.**
  - The first run is a dry run: Stowage only shows plans.
  - Each file is staged and verified, and existing files are never overwritten.
  - Any placement can be rolled back.
  - Torrents are removed from Transmission only when the category's cleanup rule allows it and every file is verified.
- **Modes.** Dry run, approve each placement, or fully automatic.
- **Journal.** Every step is recorded and can be filtered by torrent and level.

## Requirements

- Linux with Docker and Docker Compose. Images are built for `amd64` and `arm64`.
- Transmission 4.0 or 4.1, for example `lscr.io/linuxserver/transmission`.
- One folder (the *library root*) that contains both the Transmission downloads and your library folders, on one filesystem. See [Hardlinks](#hardlinks).

## Install

1. Create a folder on the server and put [`compose.yaml`](compose.yaml) and [`.env.example`](.env.example) there.
2. Copy `.env.example` to `.env` and fill it in:

   | Variable | Meaning | Default |
   |---|---|---|
   | `PUID`, `PGID` | uid and gid that own the created files. Use the same as Transmission. | required |
   | `STOWAGE_ADMIN_PASSWORD` | Web UI password | required |
   | `STOWAGE_LIBRARY_DIR` | Library root on the server, mounted as `/data`. Must exist. | required |
   | `STOWAGE_STATE_DIR` | Database and keys, mounted as `/state`. Created on start. | required |
   | `STOWAGE_TAG` | Image tag | `latest` |
   | `STOWAGE_PORT` | Web UI port on the server | `8095` |
   | `TZ` | Time zone | `Etc/UTC` |
   | `STOWAGE_DIRECTORY_MODE`, `STOWAGE_FILE_MODE` | Permissions of created folders and copied files | `775`, `664` |

3. Start it and open `http://<server>:8095`:

   ```sh
   docker compose up -d
   ```

The container starts as root only to create `/state` and hand it to `PUID:PGID`, then runs as that user. It never changes the ownership of the library.

### OpenMediaVault

With the Compose plugin: **Services → Compose → Files → Add**, paste the service from [`compose.yaml`](compose.yaml), and replace the variables with plugin tokens or plain values:

```yaml
    environment:
      PUID: ${{ uid:"media" }}
      PGID: ${{ gid:"users" }}
      TZ: ${{ tz }}
      STOWAGE_ADMIN_PASSWORD: ${STOWAGE_ADMIN_PASSWORD}
    volumes:
      - ${{ sf:"Media" }}:/data
      - CHANGE_TO_COMPOSE_DATA_PATH/stowage:/state
```

Put `STOWAGE_ADMIN_PASSWORD=…` into the file's env field, then **Save** and **Up**. Use the user and group that Transmission runs as, and the shared folder that holds both downloads and the library.

## First run

Stowage starts in dry-run mode. The *Getting started* card on the *Downloads* page lists what is left to set up:

1. **Transmission.** Enter the address of the Transmission web UI, for example `http://192.168.1.10:9091`, and the RPC login if one is set, then test the connection. If Transmission is in the same Docker network, use its container name: `http://transmission:9091`. A 401 means a wrong login. A 403 means the Transmission whitelist blocks Stowage: check `WHITELIST` and `HOST_WHITELIST` in the linuxserver image.
2. **Download folder.** Enter the download path *as Transmission sees it* and the same folder *relative to the library root*. Example: Transmission mounts `…/Media/Downloads` as `/downloads`, and Stowage mounts `…/Media` as `/data`. Then `/downloads` maps to `Downloads`.
3. **Categories.** Set a destination folder for each category you use, relative to the library root, for example `Movies`. The folder must exist.
4. **Diagnostics.** This section of *Settings* checks the connection, the download folder and, for each category, write access and hardlinks.
5. **Plans.** Review the plans on the *Downloads* page. When they look right, switch the mode to *Approval* or *Automatic*.

From a shell you can also print the plans: `docker compose run --rm stowage plan`.

## Hardlinks

A hardlink only works within one filesystem, and Docker treats two volumes as two filesystems even on the same disk. So mount the library root as a single `/data` volume, with the downloads inside it. With a mergerfs pool, use a create policy that keeps new files on the source disk, such as `epmfs`, or choose *Copy* for the category.

## Remote access

Stowage is meant for the local network: it serves plain HTTP and has a single admin password. The safest way to reach it from outside is a VPN to your home network (WireGuard, Tailscale, your router's VPN server). Don't forward the port directly.

If it has to be on the internet, put it behind a reverse proxy with HTTPS, for example Caddy:

```
stowage.example.com {
    reverse_proxy 127.0.0.1:8095
}
```

Stowage allows 5 login attempts per minute from one address, which slows down guessing but does not stop it. Stop it at the proxy: add the proxy's own authentication, or ban addresses with fail2ban or CrowdSec on the proxy's access log (a failed login is `POST /api/auth/login` answered with `401`). Behind a proxy Stowage sees every request as coming from the proxy, so its own log is not the place to ban from.

Stowage logs every login attempt on one line with the client address:

```
2026-12-03T18:20:11+00:00 warn: Stowage.Service.Controllers.AuthController[0] Failed login from 192.168.1.23
```

A fail2ban filter for this log is `failregex = Failed login from <HOST>$`. It is useful when clients connect to Stowage directly, for example over a VPN.

## Updating

```sh
docker compose pull && docker compose up -d
```

On OpenMediaVault: **Pull**, then **Up**. Tags:
- `latest` is the latest release;
- `X.Y.Z` is an exact version;
- `edge` is built from `main`.

Database migrations run on start. **Downgrading after an upgrade is not supported:** back up the state folder first if you may want to go back.

## Backup

Stop the container and copy the state folder. Categories and rules can also be exported and imported as a JSON file in *Settings*. The export leaves out the Transmission password, so enter it again after you import on a new server.

## Health check

`GET /api/health` answers `{"status":"healthy","version":"…"}` without a login. The image has a Docker `HEALTHCHECK` on this endpoint, so `docker ps` shows the container as `healthy`.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for building, testing and releasing, and [docs/architecture.md](docs/architecture.md) for how it works inside.

## License

[MIT](LICENSE)
