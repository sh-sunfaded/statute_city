#!/usr/bin/env bash
# Builds the release Android App Bundle, derives the installable files from it, and (when a device is attached)
# installs the bundle on the device and checks that the app starts.
#   scripts/ci/android-release.sh
# Outputs in $OUT_DIR (default out/android):
#   StatuteCity.aab               release bundle (IL2CPP, ARM64, non-development)
#   StatuteCity-universal.apks    bundletool universal archive (what a tester can install with bundletool)
#   StatuteCity.apk               the universal APK taken out of that archive (installable with adb install / by hand)
#   SHA256SUMS                    checksums of the three files
#   device-screen.png, device-check.log   from the device check
# Required env:
#   UNITY             Unity editor executable (6000.3.x, with Android Build Support, SDK/NDK and OpenJDK)
# Optional env:
#   UNITY_WRAPPER     command prefix for the editor and for the bundled JDK (e.g. an FHS environment on NixOS)
#   ADB               adb executable (default: adb)        ANDROID_SERIAL   which device when several are attached
#   VERIFY_DEVICE     auto (default: check when a device is attached) | 1 (a device is required) | 0 (skip)
#   STATUTECITY_VERSION, STATUTECITY_VERSION_CODE   bundle version name / code
#   STATUTECITY_KEYSTORE, STATUTECITY_KEYSTORE_PASS, STATUTECITY_KEY_ALIAS, STATUTECITY_KEY_PASS
#                     release signing. Without them everything is signed with ~/.android/debug.keystore (tester builds only).
# Exit codes: 0 ok, 1 a step or the device check failed, 2 usage error.
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
: "${UNITY:?set UNITY to the Unity editor executable}"
out="${OUT_DIR:-$root/out/android}"
adb="${ADB:-adb}"
verify="${VERIFY_DEVICE:-auto}"
pkg="com.DefaultCompany.StatuteCity"
mkdir -p "$out"
cd "$root"

unity_dir="$(cd "$(dirname "$UNITY")" && pwd)"
android_player="$unity_dir/Data/PlaybackEngines/AndroidPlayer"
java="$android_player/OpenJDK/bin/java"
bundletool="$(ls "$android_player"/Tools/bundletool-all-*.jar 2> /dev/null | head -n1 || true)"
if [ ! -x "$java" ] || [ -z "$bundletool" ]; then
  echo "the Unity Android module (OpenJDK, bundletool) is not installed next to $UNITY" >&2
  exit 1
fi

if [ -n "${STATUTECITY_KEYSTORE:-}" ]; then
  ks=(--ks="$STATUTECITY_KEYSTORE" --ks-pass="pass:${STATUTECITY_KEYSTORE_PASS:?}" --ks-key-alias="${STATUTECITY_KEY_ALIAS:?}" --key-pass="pass:${STATUTECITY_KEY_PASS:?}")
else
  [ -f "$HOME/.android/debug.keystore" ] || { echo "no STATUTECITY_KEYSTORE and no ~/.android/debug.keystore to sign with" >&2; exit 1; }
  ks=(--ks="$HOME/.android/debug.keystore" --ks-pass=pass:android --ks-key-alias=androiddebugkey --key-pass=pass:android)
fi
# shellcheck disable=SC2206  # the wrapper is a command prefix and must split into words
jwrap=(${UNITY_WRAPPER:-})
bt() { "${jwrap[@]}" "$java" -jar "$bundletool" "$@"; }

echo "::group::sync plugins"
./scripts/sync-unity-plugins.sh
echo "::endgroup::"

echo "::group::build release bundle"
rm -rf unity/StatuteCity/Build/AndroidRelease
# shellcheck disable=SC2086
${UNITY_WRAPPER:-} "$UNITY" -batchmode -quit -projectPath unity/StatuteCity -executeMethod StatuteCity.EditorTools.BuildPlayer.BuildAndroidRelease -logFile "$out/unity-build.log" \
  || { echo "bundle build failed; tail of $out/unity-build.log:" >&2; tail -n 40 "$out/unity-build.log" >&2 || true; exit 1; }
cp unity/StatuteCity/Build/AndroidRelease/StatuteCity.aab "$out/StatuteCity.aab"
echo "::endgroup::"

echo "::group::apks and apk"
rm -f "$out/StatuteCity-universal.apks" "$out/StatuteCity.apk"
bt build-apks --bundle="$out/StatuteCity.aab" --output="$out/StatuteCity-universal.apks" --mode=universal "${ks[@]}"
unzip -p "$out/StatuteCity-universal.apks" universal.apk > "$out/StatuteCity.apk"
( cd "$out" && sha256sum StatuteCity.aab StatuteCity-universal.apks StatuteCity.apk > SHA256SUMS )
ls -l "$out"
echo "::endgroup::"

device_present() { "$adb" get-state > /dev/null 2>&1 && [ "$("$adb" get-state 2> /dev/null)" = device ]; }
if [ "$verify" = 0 ]; then echo "device check skipped"; exit 0; fi
if ! device_present; then
  if [ "$verify" = 1 ]; then echo "VERIFY_DEVICE=1 but no device is attached" >&2; exit 1; fi
  echo "no device attached: device check skipped"
  exit 0
fi

echo "::group::device check"
log="$out/device-check.log"
: > "$log"
note() { echo "$*" | tee -a "$log"; }
fail() { note "FAILED: $*"; exit 1; }
note "device: $("$adb" shell getprop ro.product.model | tr -d '\r') (Android $("$adb" shell getprop ro.build.version.release | tr -d '\r'), $("$adb" shell getprop ro.product.cpu.abi | tr -d '\r'))"

# Install from the bundle itself (device-specific split APKs), the way the store would.
tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
bt build-apks --bundle="$out/StatuteCity.aab" --output="$tmp/device.apks" --connected-device --adb="$(command -v "$adb" || echo "$adb")" "${ks[@]}" > /dev/null
"$adb" uninstall "$pkg" > /dev/null 2>&1 || true
bt install-apks --apks="$tmp/device.apks" --adb="$(command -v "$adb" || echo "$adb")" > /dev/null
note "installed from the bundle"
"$adb" shell dumpsys package "$pkg" | grep -q "DEBUGGABLE" && fail "the installed app is debuggable (not a release build)"

# Start, keep running, no crash.
"$adb" shell input keyevent KEYCODE_WAKEUP || true
"$adb" shell wm dismiss-keyguard || true
"$adb" logcat -c
"$adb" shell monkey -p "$pkg" -c android.intent.category.LAUNCHER 1 > /dev/null
sleep 12
pid="$("$adb" shell pidof "$pkg" | tr -d '\r' || true)"
[ -n "$pid" ] || fail "the app is not running 12 s after launch"
note "running, pid $pid"
if "$adb" logcat -d | grep -E "FATAL EXCEPTION|Fatal signal|AndroidRuntime: Shutting down" | grep -q .; then fail "crash in logcat"; fi
note "no crash in logcat"

# The bridge must stay closed in a release build, even when asked for with -bridge.
activity="$("$adb" shell cmd package resolve-activity --brief -c android.intent.category.LAUNCHER "$pkg" | tail -n1 | tr -d '\r')"
"$adb" shell am force-stop "$pkg"
"$adb" shell rm -f "/sdcard/Android/data/$pkg/files/bridge.json"
"$adb" shell am start -n "$activity" -e unity "-bridge" > /dev/null
sleep 8
if "$adb" shell "ls /sdcard/Android/data/$pkg/files/bridge.json" > /dev/null 2>&1; then fail "the release build opened the bridge"; fi
[ -n "$("$adb" shell pidof "$pkg" | tr -d '\r' || true)" ] || fail "the app stopped after the -bridge launch"
note "the bridge stays closed with -bridge"

"$adb" exec-out screencap -p > "$out/device-screen.png"
size="$(wc -c < "$out/device-screen.png")"
[ "$size" -gt 10000 ] || fail "the screen capture is empty ($size bytes)"
note "screen captured ($size bytes)"
"$adb" shell am force-stop "$pkg"
note "device check OK"
echo "::endgroup::"
