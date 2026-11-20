#!/bin/sh
set -eu

export DISPLAY="${DISPLAY:-:0}"

if ! xdpyinfo -display "$DISPLAY" >/dev/null 2>&1; then
    display_number=${DISPLAY##*:}
    display_number=${display_number%%.*}
    rm -f "/tmp/.X${display_number}-lock" "/tmp/.X11-unix/X${display_number}"
fi

xvfb_pid=
openbox_pid=
vnc_pid=
app_pid=

cleanup() {
    for pid in "$app_pid" "$vnc_pid" "$openbox_pid" "$xvfb_pid"; do
        if [ -n "$pid" ]; then
            kill "$pid" 2>/dev/null || true
        fi
    done
}

trap cleanup EXIT INT TERM

Xvfb "$DISPLAY" -screen 0 "${SCREEN_GEOMETRY:-1600x900x24}" -ac -noreset &
xvfb_pid=$!

until xdpyinfo -display "$DISPLAY" >/dev/null 2>&1; do
    if ! kill -0 "$xvfb_pid" 2>/dev/null; then
        wait "$xvfb_pid"
    fi
    sleep 0.2
done

openbox --sm-disable &
openbox_pid=$!

x11vnc -display "$DISPLAY" -forever -shared -nopw -rfbport 5900 &
vnc_pid=$!

"$@" &
app_pid=$!
wait "$app_pid"