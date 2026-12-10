#!/usr/bin/env bash
set -euo pipefail

: "${TRANSMISSION_TAG:?set TRANSMISSION_TAG}"
: "${STOWAGE_IMAGE:?set STOWAGE_IMAGE}"

work="${RUNNER_TEMP:-/tmp}/stowage-smoke"
logs_dir="${SMOKE_LOGS_DIR:-${RUNNER_TEMP:-/tmp}/stowage-smoke-logs}"
compose_file="$(pwd)/tests/smoke/compose.yaml"
base_url="http://127.0.0.1:18095"
cookies="$work/cookies.txt"
response="$work/response.json"
torrent_name="Some.Movie.2024.1080p.WEB-DL"
movies_name="Movies"
transmission_auth="smoke:smoke-pass"
negative_container="stowage-smoke-no-puid"
timeout_seconds=120

PUID=$(id -u)
PGID=$(id -g)
SMOKE_DIR="$work"
export TRANSMISSION_TAG STOWAGE_IMAGE PUID PGID SMOKE_DIR

say() {
    echo "smoke: $*"
}

fail() {
    echo "smoke: FAIL $*" >&2
    exit 1
}

dc() {
    docker compose -f "$compose_file" "$@"
}

cleanup() {
    local status=$?
    if [ "$status" -ne 0 ]; then
        mkdir -p "$logs_dir"
        dc logs --no-color transmission > "$logs_dir/transmission.log" 2>&1 || true
        dc logs --no-color stowage > "$logs_dir/stowage.log" 2>&1 || true
        dc ps -a > "$logs_dir/ps.txt" 2>&1 || true
        echo "smoke: container logs in $logs_dir" >&2
    fi
    docker rm -f "$negative_container" > /dev/null 2>&1 || true
    dc down -v --remove-orphans > /dev/null 2>&1 || true
    if ! rm -rf "$work" 2> /dev/null; then
        docker run --rm -v "$(dirname "$work"):/x" alpine rm -rf "/x/$(basename "$work")" || true
    fi
    exit "$status"
}

wait_until() {
    local what=$1
    shift
    local deadline=$((SECONDS + timeout_seconds))
    until "$@" > /dev/null 2>&1; do
        if [ "$SECONDS" -ge "$deadline" ]; then
            fail "$what: not reached within ${timeout_seconds} s"
        fi
        sleep 2
    done
}

transmission_remote() {
    dc exec -T -u abc transmission transmission-remote localhost:9091 -n "$transmission_auth" "$@"
}

transmission_ready() {
    transmission_remote -l
}

torrent_complete() {
    local info
    info=$(transmission_remote -t 1 -i)
    grep -q "Percent Done: 100%" <<< "$info" && ! grep -Eq "State: (Will Verify|Verifying)" <<< "$info"
}

stowage_ready() {
    [ "$(curl -s -o /dev/null -w '%{http_code}' "$base_url/api/auth/me")" = "401" ]
}

stowage_healthy() {
    [ "$(docker inspect --format "{{.State.Health.Status}}" "$(dc ps -q stowage)")" = "healthy" ]
}

failed_login_logged() {
    dc logs --no-color --no-log-prefix stowage | grep -Eq \
        '^[0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9:]{8}\+00:00 warn: Stowage\.Service\.Controllers\.AuthController\[0\] Failed login from [0-9.]+$'
}

api() {
    local method=$1
    local path=$2
    local body=${3-}
    local args=(-sS -o "$response" -w '%{http_code}' -b "$cookies" -c "$cookies" -X "$method")
    if [ "$method" != "GET" ]; then
        args+=(-H "X-Stowage-Request: 1")
    fi
    if [ -n "$body" ]; then
        args+=(-H "Content-Type: application/json" --data-binary "$body")
    fi
    api_status=$(curl "${args[@]}" "$base_url$path")
    api_body=$(cat "$response")
}

expect_status() {
    [ "$api_status" = "$1" ] || fail "$2: HTTP $api_status instead of $1, response: $api_body"
}

login() {
    api POST /api/auth/login '{"password":"smoke-admin"}'
    expect_status 204 "sign-in"
}

find_placement() {
    api GET /api/placements
    expect_status 200 "GET /api/placements"
    placement=$(jq -c --arg name "$torrent_name" 'map(select(.torrentName == $name)) | first // empty' <<< "$api_body")
}

show_placement() {
    api GET "/api/placements/$1"
    echo "smoke: placement $1 (HTTP $api_status):" >&2
    jq . <<< "$api_body" >&2 || echo "$api_body" >&2
}

placement_source_removed() {
    find_placement
    jq -e '.sourceRemoved == true' <<< "${placement:-null}"
}

torrent_removed() {
    local list
    list=$(transmission_remote -l) && ! grep -qF "$torrent_name" <<< "$list"
}

rm -rf "$work"
trap cleanup EXIT
mkdir -p "$work/lib/Downloads/$torrent_name" "$work/lib/Movies" "$work/config"
touch "$cookies"
source_file="$work/lib/Downloads/$torrent_name/$torrent_name.mkv"
head -c $((20 * 1024 * 1024)) /dev/urandom > "$source_file"
say "prepared: $work, PUID=$PUID, PGID=$PGID, Transmission $TRANSMISSION_TAG, image $STOWAGE_IMAGE"

dc up -d --quiet-pull
wait_until "Transmission answers RPC" transmission_ready
say "Transmission $TRANSMISSION_TAG answers RPC with authentication"
wait_until "Stowage answers 401 on /api/auth/me" stowage_ready
say "Stowage is up, /api/auth/me without sign-in returns 401"

api GET /api/health
expect_status 200 "GET /api/health"
reported_version=$(jq -r ".version" <<< "$api_body")
if [ -n "${STOWAGE_EXPECTED_VERSION:-}" ]; then
    [ "$reported_version" = "$STOWAGE_EXPECTED_VERSION" ] \
        || fail "version in /api/health: $reported_version instead of $STOWAGE_EXPECTED_VERSION"
fi
wait_until "Docker HEALTHCHECK: healthy" stowage_healthy
say "/api/health without sign-in returns 200, version $reported_version, Docker reports the container healthy"

transmission_remote --no-incomplete-dir > /dev/null
dc exec -T -u abc transmission transmission-create -o /config/smoke.torrent "/downloads/$torrent_name" > /dev/null
transmission_remote -a /config/smoke.torrent -w /downloads > /dev/null
transmission_remote -t 1 -v > /dev/null
wait_until "torrent complete in Transmission" torrent_complete
say "torrent $torrent_name added to Transmission and verified at 100%"

index_status=$(curl -sS -o "$work/index.html" -w '%{http_code}' "$base_url/")
[ "$index_status" = "200" ] || fail "GET /: HTTP $index_status"
grep -q '<div id="app">' "$work/index.html" || fail "GET /: no <div id=\"app\">: $(head -c 300 "$work/index.html")"
say "GET / serves the interface (200, <div id=\"app\">)"

api POST /api/auth/login '{"password":"wrong-password"}'
expect_status 401 "sign-in with a wrong password"
wait_until "failed sign-in line in the Stowage log" failed_login_logged
say "failed sign-in logged as one line with an IPv4 address"

login
say "signed in with the admin password"

api GET /api/settings
expect_status 200 "GET /api/settings"
movies_id=$(jq -r --arg name "$movies_name" '.categories[] | select(.name == $name) | .id' <<< "$api_body")
[ -n "$movies_id" ] || fail "no category $movies_name in settings: $(jq -c '[.categories[].name]' <<< "$api_body")"
settings=$(jq -c --arg name "$movies_name" '
    .transmission = { url: "transmission:9091", user: "smoke", password: "smoke-pass" }
    | .mode = "Automatic"
    | .pathMapping = { transmissionDownloadDir: "/downloads", librarySourceDir: "Downloads" }
    | .categories |= map(if .name == $name then .destination = "Movies" else . end)
' <<< "$api_body")
api PUT /api/settings "$settings"
expect_status 200 "PUT /api/settings"
saved_url=$(jq -r '.transmission.url' <<< "$api_body")
[ "$saved_url" = "http://transmission:9091/transmission/rpc" ] || fail "transmission.url after saving: $saved_url"
jq -e '.transmission.password == null' <<< "$api_body" > /dev/null \
    || fail "transmission.password in the PUT response: $(jq -c '.transmission.password' <<< "$api_body")"
say "settings saved: URL normalized to $saved_url, password not returned"

api GET /api/diagnostics
expect_status 200 "GET /api/diagnostics"
jq -e '.transmission.ok == true' <<< "$api_body" > /dev/null \
    || fail "Transmission diagnostics: $(jq -c '.transmission' <<< "$api_body")"
jq -e --arg id "$movies_id" '.categories[] | select(.categoryId == $id) | .exists and .writable and .hardlinkSupported' \
    <<< "$api_body" > /dev/null \
    || fail "diagnostics of category $movies_name: $(jq -c --arg id "$movies_id" '.categories[] | select(.categoryId == $id)' <<< "$api_body")"
say "diagnostics: Transmission reachable, folder Movies exists, is writable, hardlinks work"

api POST /api/scan
expect_status 202 "POST /api/scan"
deadline=$((SECONDS + timeout_seconds))
placement_status=""
placement_id=""
while :; do
    find_placement
    placement_status=$(jq -r '.status // empty' <<< "${placement:-null}")
    placement_id=$(jq -r '.id // empty' <<< "${placement:-null}")
    case "$placement_status" in
        Done)
            break
            ;;
        Failed | Unclassified | Ignored | RolledBack)
            show_placement "$placement_id"
            fail "placement $torrent_name: status $placement_status"
            ;;
    esac
    if [ "$SECONDS" -ge "$deadline" ]; then
        if [ -n "$placement_id" ]; then
            show_placement "$placement_id"
        fi
        fail "placement $torrent_name did not reach Done within ${timeout_seconds} s, status: ${placement_status:-no placement}"
    fi
    sleep 2
done
say "placement $placement_id is Done"

destination_file="$work/lib/Movies/Some Movie (2024)/$torrent_name.mkv"
[ -f "$destination_file" ] \
    || fail "destination file not found in lib/Movies/Some Movie (2024): $(find "$work/lib/Movies" | sed "s|^$work/||")"
source_inode=$(stat -c %i "$source_file")
destination_inode=$(stat -c %i "$destination_file")
[ "$source_inode" = "$destination_inode" ] \
    || fail "not a hardlink: source inode $source_inode, destination inode $destination_inode (${destination_file#"$work"/})"
say "hardlink: ${destination_file#"$work"/} and the source share inode $source_inode"

root_owned=$(find "$work/lib" -user 0)
[ -z "$root_owned" ] || fail "lib has files owned by root: $root_owned"
say "lib has no files or folders owned by root"
state_owner=$(stat -c %u "$work/state")
[ "$state_owner" = "$PUID" ] || fail "state folder owner: $state_owner instead of $PUID"
foreign_state=$(find "$work/state" ! -user "$PUID")
[ -z "$foreign_state" ] || fail "state folder has files of other owners: $foreign_state"
say "state folder created by the entrypoint and owned by PUID $PUID"

set +e
plan_output=$(dc run --rm -T stowage plan 2>&1)
plan_code=$?
set -e
[ "$plan_code" = "0" ] || fail "plan: exit code $plan_code, output: $plan_output"
grep -q "Movies/" <<< "$plan_output" || fail "plan: no Movies/ in the output: $plan_output"
say "docker compose run --rm stowage plan: exit code 0, destination in Movies/"

dc restart stowage > /dev/null
wait_until "Stowage after restart" stowage_ready
login
find_placement
restarted_status=$(jq -r '.status // empty' <<< "${placement:-null}")
restarted_id=$(jq -r '.id // empty' <<< "${placement:-null}")
[ "$restarted_id" = "$placement_id" ] && [ "$restarted_status" = "Done" ] \
    || fail "placement after restart: id ${restarted_id:-none}, status ${restarted_status:-none}"
say "after restart placement $placement_id is still Done"

api GET /api/settings
expect_status 200 "GET /api/settings before cleanup"
settings=$(jq -c --arg name "$movies_name" '
    .categories |= map(if .name == $name then .cleanup = { kind: "Immediately", seedDays: null, ratio: null } else . end)
' <<< "$api_body")
api PUT /api/settings "$settings"
expect_status 200 "PUT /api/settings with cleanup"
api POST /api/scan
expect_status 202 "POST /api/scan for cleanup"
wait_until "placement $placement_id: source removed" placement_source_removed
wait_until "torrent removed from Transmission" torrent_removed
[ ! -e "$source_file" ] || fail "source file still exists after cleanup: ${source_file#"$work"/}"
[ -f "$destination_file" ] || fail "destination file is gone after cleanup: ${destination_file#"$work"/}"
say "cleanup: torrent removed from Transmission by hash, source file deleted, library copy ${destination_file#"$work"/} kept"

set +e
negative_output=$(timeout 60 docker run --rm --name "$negative_container" -e STOWAGE_ADMIN_PASSWORD=x "$STOWAGE_IMAGE" 2>&1)
negative_code=$?
set -e
[ "$negative_code" != "0" ] || fail "start without PUID: exit code 0, output: $negative_output"
[ "$negative_code" != "124" ] || fail "start without PUID: container did not exit within 60 s, output: $negative_output"
grep -q "Set PUID and PGID" <<< "$negative_output" || fail "start without PUID: exit code $negative_code, output: $negative_output"
say "start without PUID: exit code $negative_code and the message \"Set PUID and PGID\""

say "OK"
