#!/usr/bin/env bash
# Batch check on an attached Android device with the Development APK of the current commit (the release build has no bridge).
#   scripts/ci/android-device-check.sh
# Outputs in $OUT_DIR (default out/android-device): batch-report.json, batch.log, screenshot.png, StatuteCity-dev.apk.
# Env: UNITY (required), UNITY_WRAPPER, ADB (default adb), ANDROID_SERIAL. Exit codes: 0 all green, 1 failed, 2 no device.
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
: "${UNITY:?set UNITY to the Unity editor executable}"
out="${OUT_DIR:-$root/out/android-device}"
adb="${ADB:-adb}"
pkg="com.DefaultCompany.StatuteCity"
mkdir -p "$out"
cd "$root"
export ADB="$adb"

if [ "$("$adb" get-state 2> /dev/null || true)" != device ]; then echo "no Android device attached" >&2; exit 2; fi

./scripts/sync-unity-plugins.sh
rm -rf unity/StatuteCity/Build/Android
# shellcheck disable=SC2086
${UNITY_WRAPPER:-} "$UNITY" -batchmode -quit -projectPath unity/StatuteCity -executeMethod StatuteCity.EditorTools.BuildPlayer.BuildAndroid -logFile "$out/unity-build.log" \
  || { tail -n 40 "$out/unity-build.log" >&2 || true; exit 1; }
cp unity/StatuteCity/Build/Android/StatuteCity.apk "$out/StatuteCity-dev.apk"
"$adb" install -r -t "$out/StatuteCity-dev.apk" > /dev/null

dotnet build tools/StatuteCity.BatchCheck -c Release --nologo -v quiet
set +e
dotnet tools/StatuteCity.BatchCheck/bin/Release/net8.0/StatuteCity.BatchCheck.dll --with-slm --require-screenshot --startup-timeout 120 \
  --report "$out/batch-report.json" -- scripts/android-bridge-launch.sh '{bridgeJson}' 2>&1 | tee "$out/batch.log"
status=${PIPESTATUS[0]}
set -e
shot="$(grep -o '"detail":"[^"]*"' "$out/batch-report.json" 2> /dev/null | head -n1 | cut -d'"' -f4 || true)"
if [ -n "$shot" ]; then "$adb" pull "$shot" "$out/screenshot.png" > /dev/null 2>&1 || true; fi
"$adb" shell am force-stop "$pkg" || true
"$adb" forward --remove-all || true
if [ "$status" -eq 0 ] && ! grep -q '^{"errors":\[\],"ok":true' "$out/batch-report.json"; then status=1; fi
echo "result: $([ "$status" -eq 0 ] && echo ALL GREEN || echo FAILED)"
exit "$([ "$status" -eq 0 ] && echo 0 || echo 1)"
