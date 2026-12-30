#!/bin/bash
# Writes tests/golden/*.json: what the original Roblox rules answer, taken from the frozen commit.
# Usage: bash tools/roblox/golden.sh [folder of the Roblox repository]   (needs lune)
set -euo pipefail
here=$(cd "$(dirname "$0")/../.." && pwd)
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
git -C "${1:-$HOME/Documents/roblox}" archive f7501d7 src/shared | tar -x -C "$tmp"
cp "$here/tools/roblox/golden.luau" "$tmp/"
cd "$tmp" && "${LUNE:-$HOME/.local/bin/lune}" run golden.luau "$here/tests/golden"
