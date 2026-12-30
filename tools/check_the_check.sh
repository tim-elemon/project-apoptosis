#!/bin/bash
# Proves that check.sh stops at broken code: it breaks something, expects a failure and puts it back.
cd "$(dirname "$0")/.."
bad=0
try() { # name, file, text to add
	local copy; copy=$(mktemp); cp "$2" "$copy"; printf '%s\n' "$3" >> "$2"
	if bash tools/check.sh > /dev/null; then echo "NOT CAUGHT: $1"; bad=1; else echo "caught: $1"; fi
	cp "$copy" "$2"; rm "$copy"
}
try "code that does not compile" game/dev/Shoot.cs "class {"
try "a compiler warning" rules/Boarding.cs "class Unused { void M() { int x; } }"
try "a failing test" tests/CombatMathTests.cs "public class Broken { [Xunit.Fact] public void No() => Xunit.Assert.True(false); }"
bash tools/check.sh || bad=1
exit $bad
