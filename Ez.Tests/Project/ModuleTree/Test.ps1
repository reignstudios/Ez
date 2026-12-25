# `bin\cache\tree.ini` records the files that were parsed, with their time and size, and a stamp for every
# folder that is raised to the newest time below it. The test edits a copy of `Source`.

$work = Join-Path $env:TEMP "ez_project_ModuleTree"
if (Test-Path $work) { Remove-Item -Recurse -Force $work }
Copy-Item -Recurse (Join-Path $script:caseDir "Source") $work
Set-Location $work
$tree = "bin\cache\tree.ini"

# The sections of tree.ini, by header.
function Read-Tree {
	$sections = @{}
	$header = ""
	foreach ($line in Get-Content $tree) {
		if ($line.StartsWith("[")) { $header = $line; $sections[$header] = "" }
		elseif ($header -ne "") { $sections[$header] += $line + "`n" }
	}
	return $sections
}
function Get-Changed($before, $after) {
	$changed = @()
	foreach ($key in $after.Keys) { if ($before[$key] -ne $after[$key]) { $changed += $key } }
	foreach ($key in $before.Keys) { if (-not $after.ContainsKey($key)) { $changed += $key } }
	return ,($changed | Sort-Object)
}
function Expect-Changed($before, $after, [string[]]$expected, [string]$what) {
	$changed = (Get-Changed $before $after) -join "; "
	$wanted = ($expected | Sort-Object) -join "; "
	if ($changed -ne $wanted) { Fail "$what`n      changed: $changed`n      wanted:  $wanted" }
}

# `check` reads every file and writes nothing.
Expect-Fail (Ez check Main) "Next.z needs Split.extra"
Expect-NoFile "bin"

# A build records what it parsed, and nothing about a module it did not load.
Expect-Pass (Ez build Main) "first build"
Expect-File $tree
$first = Read-Tree
if (-not $first.ContainsKey("[file $work\Deep\Leaf.z]")) { Fail "no record of Deep\Leaf.z" }
elseif (-not $first["[file $work\Deep\Leaf.z]"].Contains("embedded=Inner, Inner.Most")) { Fail "Deep\Leaf.z does not list its module blocks" }
if (-not $first["[file $work\Main.z]"].Contains("entry=yes")) { Fail "Main.z is not recorded as the entry" }
if ($first.ContainsKey("[file $work\Tool.z]")) { Fail "Tool.z was not loaded, but has a record" }

# An edit changes the record of the file and the stamps above it, and nothing else.
Start-Sleep -Milliseconds 50
Add-Content "Deep\Leaf.z" "# edited"
Expect-Pass (Ez build Main) "build after an edit"
$edited = Read-Tree
Expect-Changed $first $edited @("[file $work\Deep\Leaf.z]", "[folder $work\Deep]", "[folder $work]", "[package $work]") "an edit of Deep\Leaf.z"

# A file added to a module is picked up, and a file that is removed loses its record.
Expect-Fail (Ez build Main -reparse) "Next.z needs Split.extra"
Set-Content "Split-new.z" "func extra() Int { return 3 }"
Expect-Pass (Ez build Main -reparse) "Split-new.z is part of Split"
$added = Read-Tree
if (-not $added.ContainsKey("[file $work\Split-new.z]")) { Fail "no record of Split-new.z" }
elseif (-not $added["[file $work\Split-new.z]"].Contains("module=Split`n")) { Fail "Split-new.z is not recorded as part of Split" }
Remove-Item "Split-new.z"
Remove-Item "Next.z"
Expect-Pass (Ez build Main) "build after removing files"
$removed = Read-Tree
if ($removed.ContainsKey("[file $work\Split-new.z]") -or $removed.ContainsKey("[file $work\Next.z]")) { Fail "a removed file kept its record" }

# Without a module name, the top-level modules are parsed to find the entry point, and then recorded.
Expect-Pass (Ez build) "build without a name"
$named = Read-Tree
if (-not $named["[file $work\Tool.z]"].Contains("entry=no")) { Fail "Tool.z is not recorded as having no entry" }

# A file with the same time and size is trusted without being read: the swapped file is not seen.
$tool = Get-Item "Tool.z"
$time = $tool.LastWriteTimeUtc
$text = "init main() {}".PadRight($tool.Length, " ")
Set-Content "Tool.z" $text -NoNewline
(Get-Item "Tool.z").LastWriteTimeUtc = $time
Expect-Pass (Ez build) "a file with the same time and size is not read"

# An older time counts as a change, as a restored file has one: the file is parsed again.
(Get-Item "Tool.z").LastWriteTimeUtc = $time.AddDays(-1)
Expect-Fail (Ez build) "the restored file declares a second entry point"
Expect-Output "Multiple entry modules"
Remove-Item "Tool.z"

# A missing or damaged tree.ini is made again.
Remove-Item $tree
Expect-Pass (Ez build Main) "build"
$good = Get-Content $tree -Raw
Remove-Item $tree
Expect-Pass (Ez build Main) "build without tree.ini"
if ((Get-Content $tree -Raw) -ne $good) { Fail "tree.ini was not made again as it was" }
Set-Content $tree "format=1`n[file broken"
Expect-Pass (Ez build Main) "build with a damaged tree.ini"
if ((Get-Content $tree -Raw) -ne $good) { Fail "a damaged tree.ini was not replaced" }
Set-Content $tree ($good -replace "format=1", "format=0")
Expect-Pass (Ez build Main) "build with another format number"
if ((Get-Content $tree -Raw) -ne $good) { Fail "a tree.ini of another format was not replaced" }

Set-Location $script:caseDir
Remove-Item -Recurse -Force $work
