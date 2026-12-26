# A file that a section for options claims is part of its module only when such a section applies.

Set-Location App
Expect-Pass (Ez run Main) "this machine: the Windows file"
Expect-Output "window: windows"
Expect-Output "shared: 7"

# For another target the C is written and not compiled: which file was read shows in the C.
Expect-Pass (Ez write Main -target Linux.X64 -build bin-linux) "Linux: the Linux file"
Expect-Text "bin-linux\cache" '"linux"'
Expect-NoText "bin-linux\cache" '"windows"'
Expect-NoText "bin-linux\cache" '"posix"'

Expect-Pass (Ez write Main -target MacOS.ARM64 -build bin-macos) "macOS: the file two sections claim"
Expect-Text "bin-macos\cache" '"posix"'

Expect-Pass (Ez write Main -target Linux.ARM64 -build bin-arm) "Linux on ARM64: the same file through its other section"
Expect-Text "bin-arm\cache" '"posix"'

# A claimed file that is not part of the build is not read at all. An option of the program claims one here.
Expect-Pass (Ez check Main) "the broken file is not read"
Expect-Fail (Ez check Main -with Broken) "the broken file is read"
Expect-Output "missingName"

# A build with nothing changed still writes nothing.
Expect-Pass (Ez build Main) "first build"
$before = Get-FileTimes "bin"
Expect-Pass (Ez build Main) "second build"
Expect-SameFiles $before (Get-FileTimes "bin") "the second build wrote nothing"

Set-Location ..\Missing
Expect-Fail (Ez check Main) "a claim of a file that is not there"
Expect-Output "is not a file of the module"

Set-Location ..\Plain
Expect-Fail (Ez check Main) "a claim in a section without options"
Expect-Output "claims nothing"
