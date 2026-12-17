#!/usr/bin/env bash
# Subsets the Noto Serif JP / Noto Sans JP OTFs (SIL OFL 1.1) for the Unity project (docs/assets.md).
#   scripts/font-subset.sh <directory with the original noto-cjk SubsetOTF/JP files>
# Keeps JIS X 0208 (level 1 and 2 kanji and symbols), kana, ASCII/Latin-1, punctuation, arrows and shapes
# (scripts/font-subset-chars.py). Needs python3 with fontTools (pyftsubset).
set -euo pipefail
root="$(cd "$(dirname "$0")/.." && pwd)"
src="${1:?usage: $0 <dir with NotoSerifJP-*.otf and NotoSansJP-*.otf>}"
dest="$root/unity/StatuteCity/Assets/StatuteCity/Fonts"
mkdir -p "$dest"
unicodes="$(python3 -I "$root/scripts/font-subset-chars.py")"
for f in "$src"/NotoSerifJP-Light.otf "$src"/NotoSerifJP-Regular.otf "$src"/NotoSerifJP-Bold.otf "$src"/NotoSansJP-Regular.otf "$src"/NotoSansJP-Medium.otf; do
  python3 -I -m fontTools.subset "$f" --unicodes="$unicodes" --layout-features='*' --name-IDs='*' --name-languages='*' \
    --notdef-outline --output-file="$dest/$(basename "$f")"
  echo "$(basename "$f"): $(stat -c %s "$f") -> $(stat -c %s "$dest/$(basename "$f")") bytes"
done
