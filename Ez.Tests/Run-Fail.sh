#!/bin/sh
# Run one fail test: Run-Fail.sh <Name>
if [ -z "$1" ]; then
	echo "Usage: $(basename "$0") <EzModuleName>"
	exit 1
fi

tests=$(cd "$(dirname "$0")" && pwd)
root=$(dirname "$tests")
name=$(basename "$1" .z)

export EZLIB="${EZLIB:-$root/Ez.Library}"
export EZLIBC="${EZLIBC:-$root/Ez.Library.C}"

ez="$root/Ez.Driver/bin/ez"
if [ ! -x "$ez" ]; then
	echo "[ERROR] No Ez compiler."
	exit 1
fi
if [ ! -f "$tests/Fail/$name/$name.z" ]; then
	echo "[ERROR] Fail test not found: Fail/$name/$name.z"
	exit 1
fi

cd "$tests/Fail/$name" || exit 1
"$ez" check "$name" > /dev/null 2>&1
code=$?
rm -rf bin

if [ $code -ne 0 ]; then
	echo "  [PASS] Fail/$name/$name.z"
	exit 0
fi
echo "  [FAIL] Fail/$name/$name.z (expected failure, but succeeded)"
exit 1
