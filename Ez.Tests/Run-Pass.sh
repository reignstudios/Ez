#!/bin/sh
# Run one pass test: Run-Pass.sh <Name> [ez arguments, e.g. -rebuild]
if [ -z "$1" ]; then
	echo "Usage: $(basename "$0") <EzModuleName> [ez arguments, e.g. -rebuild]"
	exit 1
fi

tests=$(cd "$(dirname "$0")" && pwd)
root=$(dirname "$tests")
name=$(basename "$1" .z)
shift

export EZLIB="${EZLIB:-$root/Ez.Library}"
export EZLIBC="${EZLIBC:-$root/Ez.Library.C}"

ez="$root/Ez.Driver/bin/ez"
if [ ! -x "$ez" ]; then
	echo "[ERROR] No Ez compiler."
	exit 1
fi

# Pass tests are grouped by category: Pass/<Group>/<Name>.z
group=""
for folder in "$tests"/Pass/*/; do
	if [ -f "$folder$name.z" ]; then group=$(basename "$folder"); fi
done
if [ -z "$group" ]; then
	echo "[ERROR] Pass test not found: Pass/*/$name.z"
	exit 1
fi

# The group's bin/cache is kept between runs; pass -rebuild to bypass it.
cd "$tests/Pass/$group" || exit 1
output=$("$ez" test "$name" "$@" 2>&1)
code=$?
if [ $code -eq 0 ]; then
	echo "  [PASS] Pass/$group/$name.z"
else
	echo "  [FAIL] Pass/$group/$name.z"
	printf '%s\n' "$output"
fi
exit $code
