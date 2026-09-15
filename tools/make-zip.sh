#!/usr/bin/env bash
# -----------------------------------------------------------------------------
#  make-zip.sh — pack the whole project into one file you can hand to somebody.
#
#      bash tools/make-zip.sh                  -> ./فایل/FootballLife-Unity-Project.zip
#      bash tools/make-zip.sh /tmp/game.zip    -> wherever you want it
#
#  The archive contains the complete Unity project plus the tools, the browser
#  preview and the docs.  It deliberately leaves out:
#    * .git            (history, not project content)
#    * Library/ Temp/  (Unity rebuilds these on first open)
#    * *.apk  *.zip    (unrelated files that happened to sit in the folder)
#  Extracting it anywhere gives a folder that Unity can open directly.
# -----------------------------------------------------------------------------
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
# default: straight into the repository folder that is meant to hold it, so the
# committed copy can be refreshed with a single command
OUT="${1:-$ROOT/فایل/FootballLife-Unity-Project.zip}"
NAME="FootballLife-Unity-Project"

command -v zip >/dev/null || { echo "make-zip: 'zip' is not installed"; exit 1; }

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

mkdir -p "$TMP/$NAME"
cd "$ROOT"
tar -cf - --exclude=.git --exclude='*.apk' --exclude='*.zip' --exclude=Library --exclude=Temp \
    Assets Packages ProjectSettings Preview tools Docs README.md .gitignore 2>/dev/null \
  | (cd "$TMP/$NAME" && tar -xf -)

mkdir -p "$(dirname "$OUT")"
rm -f "$OUT"
(cd "$TMP" && zip -r -X -q "$OUT" "$NAME")

echo "packed $(find "$TMP/$NAME" -type f | wc -l) files"
echo "$OUT  ($(du -h "$OUT" | cut -f1))"
( cd "$(dirname "$OUT")" && sha256sum "$(basename "$OUT")" > SHA256SUMS.txt )
echo "  sha256 written to $(dirname "$OUT")/SHA256SUMS.txt"
