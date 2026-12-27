#!/bin/sh
# Compiles and runs the Ez pass tests in this folder. Needs a C compiler and a shell, nothing else.
#   sh run.sh            uses `cc`
#   CC=clang sh run.sh   another compiler;  CFLAGS replaces the options
CC=${CC:-cc}
CFLAGS=${CFLAGS:--std=c11 -w -D_DEFAULT_SOURCE}
cd "$(dirname "$0")" || exit 1

echo "=== Probe ==="
# The probe starts threads. Older C libraries need `-pthread` to link them, and a compiler that does not know
# the option gets a second try without it.
if ! $CC -pthread Probe.c -o probe.out 2> probe.log; then
	if ! $CC Probe.c -o probe.out 2> probe.log; then
		echo "  [FAIL] the probe does not compile: see probe.log"
		echo "         (on a system without threads, build it with -DPROBE_NO_THREADS)"
		exit 1
	fi
fi
./probe.out > probe.ini
probeExit=$?
if [ $probeExit -ne 0 ]; then
	echo "  [FAIL] the probe failed at check $probeExit: see probe.ini"
	exit 1
fi
# The layout and the return rule of the machine, against the profile the C was written from: every such line the
# probe prints must be a line of the profile. (`long double` may be in the profile once for each C compiler.)
sed -n '/^\[Layout\]/,/^\[Build\]/p' probe.ini | grep -E '^[A-Za-z]+ = ' | tr -d '\r' > probe.values
grep -E '^[A-Za-z]+ = ' profile.ini | tr -d '\r' > profile.values
differs=0
while read -r line; do
	if ! grep -q -x -F "$line" profile.values; then
		if [ $differs -eq 0 ]; then echo "  [FAIL] the machine differs from the profile:"; fi
		differs=1
		key=${line%% =*}
		echo "    machine: $line    profile: $(grep -E "^$key = " profile.values | tr '\n' ' ')"
	fi
done < probe.values
if [ $differs -eq 0 ]; then
	echo "  [PASS] the machine matches the profile"
else
	echo "  The tests are run anyway: the C checks every layout it depends on."
fi

echo "=== Pass tests ==="
passed=0
failed=0
for folder in tests/*/; do
	name=$(basename "$folder")
	if ! $CC $CFLAGS -I runtime "$folder"*.c -o "$folder/test.out" -lm > "$folder/build.log" 2>&1; then
		echo "  [FAIL] $name does not compile: see $folder""build.log"
		failed=$((failed + 1))
		continue
	fi
	(cd "$folder" && ./test.out > run.log 2>&1)
	code=$?
	if [ $code -eq 0 ]; then
		passed=$((passed + 1))
	else
		echo "  [FAIL] $name exited with $code: see $folder""run.log"
		failed=$((failed + 1))
	fi
done

echo
echo "=== Summary: $passed passed, $failed failed ==="
[ $failed -eq 0 ]
