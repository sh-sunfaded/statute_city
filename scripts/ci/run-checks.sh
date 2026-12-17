#!/usr/bin/env bash
# Builds a player and runs the batch check against it. The same script runs in CI and on a developer machine.
#   scripts/ci/run-checks.sh <linux | linux-release | linux-il2cpp | windows>
# linux-release is a non-development player (checks that the uGUI desk is drawn in a release build, UI spec §9).
# Required env:
#   UNITY            path of the Unity editor executable (6000.3.x)
# Optional env:
#   UNITY_WRAPPER    command prefix for the editor (e.g. an FHS environment on NixOS)
#   PLAYER_WRAPPER   command prefix for the player (default: xvfb-run -a on Linux without DISPLAY, nothing otherwise;
#                    "wine" to run the Windows player on Linux). Do not pass -nographics: /screenshot needs graphics.
#   OUT_DIR          where the report, logs and screenshot go (default: out/<target>)
# Exit codes: 0 all green, 1 a step or a check failed, 2 usage error.
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
target="${1:-}"
case "$target" in
  linux)        method=BuildLinux;       player="unity/StatuteCity/Build/Linux/StatuteCity.x86_64" ;;
  linux-release) method=BuildLinuxRelease; player="unity/StatuteCity/Build/LinuxRelease/StatuteCity.x86_64" ;;
  linux-il2cpp) method=BuildLinuxIl2cpp; player="unity/StatuteCity/Build/LinuxIl2cpp/StatuteCity.x86_64" ;;
  windows)      method=BuildWindows;     player="unity/StatuteCity/Build/Windows/StatuteCity.exe" ;;
  *) echo "usage: $0 <linux|linux-release|linux-il2cpp|windows>" >&2; exit 2 ;;
esac
: "${UNITY:?set UNITY to the Unity editor executable}"
out="${OUT_DIR:-$root/out/$target}"
mkdir -p "$out"
cd "$root"

if [ -z "${PLAYER_WRAPPER+x}" ]; then
  if [ "$target" != windows ] && [ -z "${DISPLAY:-}" ] && command -v xvfb-run > /dev/null 2>&1; then PLAYER_WRAPPER="xvfb-run -a"; else PLAYER_WRAPPER=""; fi
fi

echo "::group::sync plugins"
./scripts/sync-unity-plugins.sh
echo "::endgroup::"

echo "::group::build player ($method)"
rm -rf "$(dirname "$player")"
# shellcheck disable=SC2086  # the wrapper is a command prefix and must split into words
${UNITY_WRAPPER:-} "$UNITY" -batchmode -quit -projectPath unity/StatuteCity -executeMethod "StatuteCity.EditorTools.BuildPlayer.$method" -logFile "$out/unity-build.log" \
  || { echo "player build failed; tail of $out/unity-build.log:" >&2; tail -n 40 "$out/unity-build.log" >&2 || true; exit 1; }
echo "::endgroup::"

echo "::group::build batch check"
dotnet build tools/StatuteCity.BatchCheck -c Release --nologo -v quiet
echo "::endgroup::"

echo "::group::batch check ($target)"
set +e
# shellcheck disable=SC2086
dotnet tools/StatuteCity.BatchCheck/bin/Release/net8.0/StatuteCity.BatchCheck.dll --with-slm --require-screenshot --startup-timeout 180 \
  --report "$out/batch-report.json" -- ${PLAYER_WRAPPER:-} "$player" -batchmode -logFile - -bridgeJson '{bridgeJson}' 2>&1 | tee "$out/batch.log"
status=${PIPESTATUS[0]}
set -e
echo "::endgroup::"

# Keep the screenshot next to the report so it can be attached as an artifact (the path in the report may be on another host).
shot="$(grep -o '"detail":"[^"]*"' "$out/batch-report.json" 2> /dev/null | head -n1 | cut -d'"' -f4 || true)"
if [ -n "$shot" ] && [ -f "$shot" ]; then cp "$shot" "$out/screenshot.png"; fi

# The exit code is the assertion; also require the report itself to say ok.
if [ "$status" -eq 0 ] && ! grep -q '^{"errors":\[\],"ok":true' "$out/batch-report.json"; then
  echo "batch check exited 0 but the report is not ok" >&2
  status=1
fi
echo "result: $([ "$status" -eq 0 ] && echo ALL GREEN || echo FAILED) (target $target, report $out/batch-report.json)"
exit "$([ "$status" -eq 0 ] && echo 0 || echo 1)"
