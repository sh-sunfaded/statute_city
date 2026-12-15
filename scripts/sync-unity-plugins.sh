#!/usr/bin/env bash
# Builds the Core, Slm and Bridge assemblies (netstandard2.1, Release) and copies them into the Unity project.
# The Unity project uses these DLLs instead of the sources so that Unity runs exactly the code that dotnet test checks,
# and so that data/*.json stay embedded in StatuteCity.Core.dll.
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
dotnet build "$root/src/StatuteCity.Bridge/StatuteCity.Bridge.csproj" -c Release
dest="$root/unity/StatuteCity/Assets/Plugins/StatuteCity"
mkdir -p "$dest"
cp "$root/src/StatuteCity.Core/bin/Release/netstandard2.1/StatuteCity.Core.dll" "$dest/"
cp "$root/src/StatuteCity.Slm/bin/Release/netstandard2.1/StatuteCity.Slm.dll" "$dest/"
cp "$root/src/StatuteCity.Bridge/bin/Release/netstandard2.1/StatuteCity.Bridge.dll" "$dest/"
echo "copied to $dest"
