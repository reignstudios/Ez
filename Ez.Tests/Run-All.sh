#!/bin/sh
# Run every pass and fail test. Arguments go to `ez test` (e.g. -rebuild, -Clang).
# The project tests need PowerShell (Run-Project.ps1) and are not run here.
#
# Tests run in parallel, EZ_JOBS at a time (default: one for each processor). The pass tests of one
# group share that group's bin/cache, so a group is one job and its tests run one after another.
tests=$(cd "$(dirname "$0")" && pwd)

# One job of the pool: Run-All.sh --job <Results> "<ez arguments>" --group|--fail <Name>
if [ "$1" = "--job" ]; then
	results=$2
	arguments=$3
	name=$5
	if [ "$4" = "--group" ]; then
		for file in "$tests/Pass/$name"/*.z; do
			"$tests/Run-Pass.sh" "$(basename "$file" .z)" $arguments
		done > "$results/pass-$name" 2>&1
	else
		"$tests/Run-Fail.sh" "$name" > "$results/fail-$name" 2>&1
	fi
	exit 0
fi

jobs=${EZ_JOBS:-$(getconf _NPROCESSORS_ONLN)}
results=$(mktemp -d) || exit 1
trap 'rm -rf "$results"' EXIT
expected=$(ls -d "$tests"/Pass/*/*.z "$tests"/Fail/*/ | wc -l)

# One pool for both kinds, the groups with the most tests first: the longest group then runs beside
# the fail tests, and nothing waits for it alone.
echo "=== Running $expected tests, $jobs at a time ==="
{
	for group in $(ls "$tests/Pass"); do
		echo "$(ls "$tests/Pass/$group"/*.z | wc -l) $group"
	done | sort -rn | sed 's/^[0-9]* /--group /'
	ls "$tests/Fail" | sed 's/^/--fail /'
} | xargs -P "$jobs" -n 2 "$0" --job "$results" "$*"

echo "=== Pass Tests ==="
cat "$results"/pass-*
echo
echo "=== Fail Tests ==="
cat "$results"/fail-*

passed=$(cat "$results"/* | grep -c '^  \[PASS\] ')
failed=$((expected - passed))
echo
echo "=== Project Tests are not run (Run-Project.ps1 needs PowerShell) ==="
echo "=== Summary: $passed passed, $failed failed ==="
if [ $failed -ne 0 ]; then exit 1; fi
exit 0
