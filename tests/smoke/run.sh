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
movies_name="Фильмы"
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
        echo "smoke: логи контейнеров — $logs_dir" >&2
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
            fail "$what: не дождались за ${timeout_seconds} с"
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
    [ "$api_status" = "$1" ] || fail "$2: HTTP $api_status вместо $1, ответ: $api_body"
}

login() {
    api POST /api/auth/login '{"password":"smoke-admin"}'
    expect_status 204 "вход"
}

find_placement() {
    api GET /api/placements
    expect_status 200 "GET /api/placements"
    placement=$(jq -c --arg name "$torrent_name" 'map(select(.torrentName == $name)) | first // empty' <<< "$api_body")
}

show_placement() {
    api GET "/api/placements/$1"
    echo "smoke: раскладка $1 (HTTP $api_status):" >&2
    jq . <<< "$api_body" >&2 || echo "$api_body" >&2
}

rm -rf "$work"
trap cleanup EXIT
mkdir -p "$work/lib/Downloads/$torrent_name" "$work/lib/Movies" "$work/config"
touch "$cookies"
source_file="$work/lib/Downloads/$torrent_name/$torrent_name.mkv"
head -c $((20 * 1024 * 1024)) /dev/urandom > "$source_file"
say "подготовлено: $work, PUID=$PUID, PGID=$PGID, Transmission $TRANSMISSION_TAG, образ $STOWAGE_IMAGE"

dc up -d --quiet-pull
wait_until "Transmission отвечает на RPC" transmission_ready
say "Transmission $TRANSMISSION_TAG отвечает на RPC с авторизацией"
wait_until "Stowage отвечает 401 на /api/auth/me" stowage_ready
say "Stowage запущен, /api/auth/me без входа — 401"

api GET /api/health
expect_status 200 "GET /api/health"
reported_version=$(jq -r ".version" <<< "$api_body")
if [ -n "${STOWAGE_EXPECTED_VERSION:-}" ]; then
    [ "$reported_version" = "$STOWAGE_EXPECTED_VERSION" ] \
        || fail "версия в /api/health: $reported_version вместо $STOWAGE_EXPECTED_VERSION"
fi
wait_until "Docker HEALTHCHECK: healthy" stowage_healthy
say "/api/health без входа — 200, версия $reported_version, Docker считает контейнер healthy"

transmission_remote --no-incomplete-dir > /dev/null
dc exec -T -u abc transmission transmission-create -o /config/smoke.torrent "/downloads/$torrent_name" > /dev/null
transmission_remote -a /config/smoke.torrent -w /downloads > /dev/null
transmission_remote -t 1 -v > /dev/null
wait_until "раздача завершена в Transmission" torrent_complete
say "раздача $torrent_name добавлена в Transmission и проверена на 100%"

index_status=$(curl -sS -o "$work/index.html" -w '%{http_code}' "$base_url/")
[ "$index_status" = "200" ] || fail "GET /: HTTP $index_status"
grep -q '<div id="app">' "$work/index.html" || fail "GET /: нет <div id=\"app\">: $(head -c 300 "$work/index.html")"
say "GET / отдаёт интерфейс (200, <div id=\"app\">)"

api POST /api/auth/login '{"password":"wrong-password"}'
expect_status 401 "вход с неверным паролем"
wait_until "строка о неудачном входе в журнале Stowage" failed_login_logged
say "неудачный вход записан в журнал одной строкой с IPv4-адресом"

login
say "вход с паролем администратора"

api GET /api/settings
expect_status 200 "GET /api/settings"
movies_id=$(jq -r --arg name "$movies_name" '.categories[] | select(.name == $name) | .id' <<< "$api_body")
[ -n "$movies_id" ] || fail "нет категории $movies_name в настройках: $(jq -c '[.categories[].name]' <<< "$api_body")"
settings=$(jq -c --arg name "$movies_name" '
    .transmission = { url: "transmission:9091", user: "smoke", password: "smoke-pass" }
    | .mode = "Automatic"
    | .pathMapping = { transmissionDownloadDir: "/downloads", librarySourceDir: "Downloads" }
    | .categories |= map(if .name == $name then .destination = "Movies" else . end)
' <<< "$api_body")
api PUT /api/settings "$settings"
expect_status 200 "PUT /api/settings"
saved_url=$(jq -r '.transmission.url' <<< "$api_body")
[ "$saved_url" = "http://transmission:9091/transmission/rpc" ] || fail "transmission.url после сохранения: $saved_url"
jq -e '.transmission.password == null' <<< "$api_body" > /dev/null \
    || fail "transmission.password в ответе PUT: $(jq -c '.transmission.password' <<< "$api_body")"
say "настройки сохранены: адрес нормализован в $saved_url, пароль не возвращается"

api GET /api/diagnostics
expect_status 200 "GET /api/diagnostics"
jq -e '.transmission.ok == true' <<< "$api_body" > /dev/null \
    || fail "диагностика Transmission: $(jq -c '.transmission' <<< "$api_body")"
jq -e --arg id "$movies_id" '.categories[] | select(.categoryId == $id) | .exists and .writable and .hardlinkSupported' \
    <<< "$api_body" > /dev/null \
    || fail "диагностика категории $movies_name: $(jq -c --arg id "$movies_id" '.categories[] | select(.categoryId == $id)' <<< "$api_body")"
say "диагностика: Transmission доступен, папка Movies существует, доступна на запись, хардлинки работают"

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
            fail "раскладка $torrent_name: статус $placement_status"
            ;;
    esac
    if [ "$SECONDS" -ge "$deadline" ]; then
        if [ -n "$placement_id" ]; then
            show_placement "$placement_id"
        fi
        fail "раскладка $torrent_name не дошла до Done за ${timeout_seconds} с, статус: ${placement_status:-нет раскладки}"
    fi
    sleep 2
done
say "раскладка $placement_id в статусе Done"

destination_file="$work/lib/Movies/Some Movie (2024)/$torrent_name.mkv"
[ -f "$destination_file" ] \
    || fail "файл назначения не найден в lib/Movies/Some Movie (2024): $(find "$work/lib/Movies" | sed "s|^$work/||")"
source_inode=$(stat -c %i "$source_file")
destination_inode=$(stat -c %i "$destination_file")
[ "$source_inode" = "$destination_inode" ] \
    || fail "не хардлинк: inode источника $source_inode, назначения $destination_inode (${destination_file#"$work"/})"
say "хардлинк: ${destination_file#"$work"/} и источник — один inode $source_inode"

root_owned=$(find "$work/lib" -user 0)
[ -z "$root_owned" ] || fail "в lib есть файлы root: $root_owned"
say "в lib нет файлов и каталогов от root"
state_owner=$(stat -c %u "$work/state")
[ "$state_owner" = "$PUID" ] || fail "владелец каталога состояния: $state_owner вместо $PUID"
foreign_state=$(find "$work/state" ! -user "$PUID")
[ -z "$foreign_state" ] || fail "в каталоге состояния есть чужие файлы: $foreign_state"
say "каталог состояния создан entrypoint и принадлежит PUID $PUID"

set +e
plan_output=$(dc run --rm -T stowage plan 2>&1)
plan_code=$?
set -e
[ "$plan_code" = "0" ] || fail "plan: код $plan_code, вывод: $plan_output"
grep -q "Movies/" <<< "$plan_output" || fail "plan: в выводе нет Movies/: $plan_output"
say "docker compose run --rm stowage plan — код 0, назначение в Movies/"

dc restart stowage > /dev/null
wait_until "Stowage после перезапуска" stowage_ready
login
find_placement
restarted_status=$(jq -r '.status // empty' <<< "${placement:-null}")
restarted_id=$(jq -r '.id // empty' <<< "${placement:-null}")
[ "$restarted_id" = "$placement_id" ] && [ "$restarted_status" = "Done" ] \
    || fail "после перезапуска раскладка: id ${restarted_id:-нет}, статус ${restarted_status:-нет}"
say "после перезапуска раскладка $placement_id на месте в статусе Done"

set +e
negative_output=$(timeout 60 docker run --rm --name "$negative_container" -e STOWAGE_ADMIN_PASSWORD=x "$STOWAGE_IMAGE" 2>&1)
negative_code=$?
set -e
[ "$negative_code" != "0" ] || fail "запуск без PUID: код 0, вывод: $negative_output"
[ "$negative_code" != "124" ] || fail "запуск без PUID: контейнер не завершился за 60 с, вывод: $negative_output"
grep -q "Укажите PUID и PGID" <<< "$negative_output" || fail "запуск без PUID: код $negative_code, вывод: $negative_output"
say "запуск без PUID — код $negative_code и сообщение «Укажите PUID и PGID»"

say "OK"
