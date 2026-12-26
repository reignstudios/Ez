# Writes the C of every pass test for a target into one folder, with a shell script that compiles and runs them.
# The folder is what goes to a machine that has a C compiler and a shell and no Ez compiler:
#
#     Ez.Tests\Emit-Pass.ps1 -Target Linux.X64 -Out D:\Temp\ez-linux
#     (copy the folder to the machine)
#     sh run.sh              or:  CC=clang sh run.sh
#
# `run.sh` builds and runs the probe first and compares it with the profile the C was written from, then compiles
# and runs each test, and prints the ones that failed and a summary. See PLAN_P.md, section 8.
param(
	[string]$Target = "",
	[Parameter(Mandatory = $true)][string]$Out
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if (-not $env:EZLIB) { $env:EZLIB = Join-Path $root "Ez.Library" }
if (-not $env:EZLIBC) { $env:EZLIBC = Join-Path $root "Ez.Library.C" }
$ez = Join-Path $root "Ez.Driver\bin\ez.exe"
if (-not (Test-Path $ez)) { Write-Host "[ERROR] No Ez compiler."; exit 1 }

if (Test-Path $Out) { Remove-Item -Recurse -Force $Out }
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$work = Join-Path $Out "_work"
$tests = Join-Path $Out "tests"
New-Item -ItemType Directory -Force $tests | Out-Null

$written = 0
$failed = 0
foreach ($group in Get-ChildItem (Join-Path $PSScriptRoot "Pass") -Directory) {
	foreach ($file in Get-ChildItem $group.FullName -Filter "*.z") {
		$name = $file.BaseName
		if (Test-Path $work) { Remove-Item -Recurse -Force $work }

		$arguments = @("write", $name, "-build", $work)
		if ($Target -ne "") { $arguments += @("-target", $Target) }
		Push-Location $group.FullName
		$output = & $ez @arguments 2>&1 | Out-String
		$code = $LASTEXITCODE
		Pop-Location

		$sources = @()
		if (Test-Path $work) { $sources = @(Get-ChildItem $work -Recurse -Filter "*.c") }
		if ($code -ne 0 -or $sources.Count -eq 0) {
			Write-Host "  [FAIL] $($group.Name)\$name was not written"
			$failed += 1
			continue
		}

		$folder = Join-Path $tests "$($group.Name)_$name"
		New-Item -ItemType Directory -Force $folder | Out-Null
		foreach ($source in $sources) { Copy-Item $source.FullName $folder }
		$written += 1
	}
}
if (Test-Path $work) { Remove-Item -Recurse -Force $work }

# The runtime header, the probe, and the profile the C was written from.
Copy-Item (Join-Path $env:EZLIBC "*") (New-Item -ItemType Directory -Force (Join-Path $Out "runtime")).FullName -Recurse
Copy-Item (Join-Path $root "Ez.Utils\Probe\Probe.c") $Out
$profileName = $Target
if ($profileName -eq "") {
	$profileName = "Windows.X64"
	if ($env:PROCESSOR_ARCHITECTURE -eq "ARM64") { $profileName = "Windows.ARM64" }
}
Copy-Item (Join-Path $env:EZLIB "targets\$profileName.ini") (Join-Path $Out "profile.ini")

$script = @'
#!/bin/sh
# Compiles and runs the Ez pass tests in this folder. Needs a C compiler and a shell, nothing else.
#   sh run.sh            uses `cc`
#   CC=clang sh run.sh   another compiler;  CFLAGS replaces the options
CC=${CC:-cc}
CFLAGS=${CFLAGS:--std=c11 -w -D_DEFAULT_SOURCE}
cd "$(dirname "$0")" || exit 1

echo "=== Probe ==="
if ! $CC Probe.c -o probe.out 2> probe.log; then
	echo "  [FAIL] the probe does not compile: see probe.log"
	exit 1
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
'@
[System.IO.File]::WriteAllText((Join-Path $Out "run.sh"), $script.Replace("`r`n", "`n"))

Write-Host "=== Wrote $written tests to $Out ($failed could not be written) ==="
if ($failed -ne 0) { exit 1 }
exit 0
