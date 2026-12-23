# Runs one project test: Project\<Case>\Test.ps1, with the case folder as the working folder.
# These tests cover what the driver does around a program: which modules it loads, and what it writes to `bin`.
param([Parameter(Mandatory = $true)][string]$Case)

$root = Split-Path -Parent $PSScriptRoot
if (-not $env:EZLIB) { $env:EZLIB = Join-Path $root "Ez.Library" }
if (-not $env:EZLIBC) { $env:EZLIBC = Join-Path $root "Ez.Library.C" }

$script:ezExe = Join-Path $root "Ez.Driver\bin\ez.exe"
$script:caseDir = Join-Path $PSScriptRoot "Project\$Case"
$script:output = ""
$script:failures = @()

if (-not (Test-Path $script:ezExe)) { Write-Host "[ERROR] No Ez compiler."; exit 1 }
if (-not (Test-Path (Join-Path $script:caseDir "Test.ps1"))) { Write-Host "[ERROR] Project test not found: Project\$Case\Test.ps1"; exit 1 }

function Fail([string]$message) { $script:failures += $message }

# Runs `ez` in the current folder, keeps what it printed, and returns its exit code.
function Ez {
	$script:output = (& $script:ezExe @args 2>&1 | Out-String)
	return $LASTEXITCODE
}

function Expect-Pass([int]$code, [string]$what) {
	if ($code -eq 0) { return }
	$lines = $script:output -split "`r?`n" | Where-Object { $_ -match "ERROR|error|FAILURE|Exception" } | Select-Object -First 6
	Fail "$what (expected success, but failed):`n      $($lines -join "`n      ")"
}
function Expect-Fail([int]$code, [string]$what) { if ($code -eq 0) { Fail "$what (expected failure, but succeeded)" } }

# What the last `ez` printed.
function Expect-Output([string]$text) { if (-not $script:output.Contains($text)) { Fail "output lacks '$text'" } }
function Expect-NoOutput([string]$text) { if ($script:output.Contains($text)) { Fail "output has '$text'" } }

# The modules the last `ez` loaded: it prints one line for each.
function Test-Loaded([string]$module) { return $script:output -match ("(?m)^\S+ \S+ " + [regex]::Escape($module) + "\s*$") }
function Expect-Loaded([string]$module) { if (-not (Test-Loaded $module)) { Fail "module $module was not loaded" } }
function Expect-NotLoaded([string]$module) { if (Test-Loaded $module) { Fail "module $module was loaded" } }

function Expect-File([string]$path) { if (-not (Test-Path $path)) { Fail "missing file $path" } }
function Expect-NoFile([string]$path) { if (Test-Path $path) { Fail "unexpected file $path" } }

# Text anywhere in the files of a folder.
function Test-Text([string]$folder, [string]$text) {
	if (-not (Test-Path $folder)) { return $false }
	return [bool](Get-ChildItem $folder -Recurse -File | Select-String -SimpleMatch $text -List)
}
function Expect-Text([string]$folder, [string]$text) { if (-not (Test-Text $folder $text)) { Fail "'$text' not found in $folder" } }
function Expect-NoText([string]$folder, [string]$text) { if (Test-Text $folder $text) { Fail "'$text' found in $folder" } }

# The files below a folder with their modified times and sizes, to see what a build wrote.
function Get-FileTimes([string]$folder) {
	$times = @{}
	foreach ($file in Get-ChildItem $folder -Recurse -File) { $times[$file.FullName] = "$($file.LastWriteTimeUtc.Ticks) $($file.Length)" }
	return $times
}
function Get-ChangedFiles($before, $after) {
	$changed = @()
	foreach ($path in $after.Keys) { if ($before[$path] -ne $after[$path]) { $changed += $path } }
	foreach ($path in $before.Keys) { if (-not $after.ContainsKey($path)) { $changed += $path } }
	return ,($changed | Sort-Object)
}
function Expect-SameFiles($before, $after, [string]$what) {
	$changed = Get-ChangedFiles $before $after
	if ($changed.Count -ne 0) { Fail "$what, but these changed: $($changed -join ', ')" }
}

# Each test starts without build output.
foreach ($bin in Get-ChildItem $script:caseDir -Recurse -Directory -Filter bin) { Remove-Item -Recurse -Force $bin.FullName }

Push-Location $script:caseDir
try { . (Join-Path $script:caseDir "Test.ps1") }
catch { Fail "the test script stopped: $_" }
finally { Pop-Location }

if ($script:failures.Count -eq 0) {
	Write-Host "  [PASS] Project\$Case"
	exit 0
}
Write-Host "  [FAIL] Project\$Case"
foreach ($failure in $script:failures) { Write-Host "    $failure" }
exit 1
