#!/bin/bash
# Everything that must pass before a commit: build without warnings, all tests, a start of the game without errors.
cd "$(dirname "$0")/.."; . tools/env.sh; set -o pipefail
fail() { echo "FAILED: $1"; exit 1; }
"$DOTNET" build "$WIN\\Apoptosis.slnx" -nologo -v q 2>&1 | grep -E "error|warn" | sort -u | head -20 && fail build
"$DOTNET" test "$WIN\\tests\\Tests.csproj" --no-build -nologo -v q 2>&1 | tail -25 > /tmp/apoptosis-tests.txt || { cat /tmp/apoptosis-tests.txt; fail tests; }
tail -1 /tmp/apoptosis-tests.txt
timeout 100 "$GODOT" --headless --path "$WIN" --import > /tmp/apoptosis-import.txt 2>&1
timeout 60 "$GODOT" --headless --path "$WIN" --quit-after 120 > /tmp/apoptosis-start.txt 2>&1 || { tail -20 /tmp/apoptosis-start.txt; fail start; }
grep -hE "ERROR|WARNING|Exception" /tmp/apoptosis-import.txt /tmp/apoptosis-start.txt | sort | uniq -c | head -20 && fail "errors in Godot"
echo "all checks passed"
