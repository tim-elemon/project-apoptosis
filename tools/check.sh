#!/bin/bash
# Everything that must pass before a commit: build without warnings, all tests, a start of the game without errors, movement.
cd "$(dirname "$0")/.."; . tools/env.sh
T=$(mktemp -d); trap 'rm -rf "$T"' EXIT
fail() { echo "FAILED: $1"; exit 1; }
"$DOTNET" build "$WIN\\Apoptosis.slnx" -nologo -v q > "$T/build.txt" 2>&1; built=$?
if [ $built != 0 ] || grep -q "warning" "$T/build.txt"; then grep -E "error|warning" "$T/build.txt" | sort -u | head -20; fail build; fi
# The tests run beside Godot's import; the start needs the imported files.
"$DOTNET" test "$WIN\\tests\\Tests.csproj" --no-build -nologo -v q > "$T/tests.txt" 2>&1 & tests=$!
timeout 300 "$GODOT" --headless --path "$WIN" --import > "$T/import.txt" 2>&1 || { tail -20 "$T/import.txt"; fail import; } # a fresh clone takes minutes
timeout 100 "$GODOT" --headless --path "$WIN" res://game/dev/move_test.tscn > "$T/move.txt" 2>&1 & move=$!
timeout 60 "$GODOT" --headless --path "$WIN" --quit-after 60 > "$T/start.txt" 2>&1 || { tail -20 "$T/start.txt"; fail start; }
wait $move || { grep -v "^$" "$T/move.txt" | tail -20; fail "movement against Roblox"; }
wait $tests || { tail -40 "$T/tests.txt"; fail tests; }
tail -1 "$T/tests.txt"
if grep -hE "ERROR|WARNING|Exception" "$T/import.txt" "$T/start.txt" "$T/move.txt" | sort | uniq -c | head -20 | grep .; then fail "errors in Godot"; fi
echo "all checks passed"
