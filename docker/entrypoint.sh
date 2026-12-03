#!/bin/sh
set -eu

app=/app/Stowage.Service.dll

if [ "$(id -u)" -ne 0 ]; then
    exec dotnet "$app" "$@"
fi

is_number() {
    case "$1" in
        '' | *[!0-9]*) return 1 ;;
        *) return 0 ;;
    esac
}

if ! is_number "${PUID:-}" || ! is_number "${PGID:-}"; then
    echo "Set PUID and PGID: the numeric uid and gid of the user Stowage creates files as (the same as Transmission)." >&2
    exit 1
fi

state_dir="${STOWAGE_STATE_DIR:-/state}"
mkdir -p "$state_dir"
chown -R "$PUID:$PGID" "$state_dir"
export HOME="$state_dir"

exec setpriv --reuid="$PUID" --regid="$PGID" --clear-groups dotnet "$app" "$@"
