#!/usr/bin/env bash
# Launch command for StatuteCity.BatchCheck when the bridge runs on a connected Android device (development build).
#   StatuteCity.BatchCheck ... -- scripts/android-bridge-launch.sh {bridgeJson}
# Restarts the app on the device, waits for its bridge.json, forwards the port to the host with adb, writes a host-side
# bridge.json to the given path, and then stays alive (BatchCheck treats an exited launch command as a failed start).
# BatchCheck kills this script with SIGKILL, so the app is stopped by the next launch (or by the caller at the end).
# Install the APK first (BuildPlayer.BuildAndroid, then adb install -r -t). Env: ADB (adb path), ANDROID_SERIAL (device).
set -euo pipefail
out="${1:?usage: android-bridge-launch.sh <bridge.json path>}"
adb="${ADB:-adb}"
pkg="${STATUTECITY_PACKAGE:-com.DefaultCompany.StatuteCity}"
remote="/sdcard/Android/data/$pkg/files/bridge.json"

"$adb" shell am force-stop "$pkg"
"$adb" shell rm -f "$remote"
"$adb" shell monkey -p "$pkg" -c android.intent.category.LAUNCHER 1 > /dev/null

json=""
for _ in $(seq 1 240); do
  json="$("$adb" shell cat "$remote" 2> /dev/null | tr -d '\r' || true)"
  if printf '%s' "$json" | grep -q '"port":[0-9]'; then break; fi
  json=""
  sleep 0.25
done
if [ -z "$json" ]; then echo "bridge.json did not appear on the device ($remote)" >&2; exit 1; fi

port="$(printf '%s' "$json" | grep -o '"port":[0-9]*' | head -n1 | cut -d: -f2)"
"$adb" forward "tcp:$port" "tcp:$port" > /dev/null
printf '%s' "$json" > "$out.tmp"
mv "$out.tmp" "$out"
exec sleep infinity
