# Sections of a configuration file that are for options: `[Ez.Linux]`, `[C.MSVC]`, `[Ez.Demo]`.
# Which section applied is seen by where the build goes.

Get-ChildItem -Directory -Recurse -Include out*, bin | Remove-Item -Recurse -Force

Set-Location Sections
Expect-Pass (Ez write Main -target Linux.X64) "a section for the system"
Expect-File "out-linux"
Expect-Pass (Ez build Main -target Linux.X64) "a build for another machine writes the C and stops"
Expect-Output "not this machine"
Expect-NoFile "out-linux\Main.exe"
Expect-NoFile "out-linux\Main"
Expect-Pass (Ez write Main -target Windows.X64) "a section for the system and the architecture"
Expect-File "out-windows-x64"
Expect-Pass (Ez write Main -target ARM64.Windows) "the options in any order"
Expect-File "out-windows-arm64"
Expect-Pass (Ez write Main -target MacOS.ARM64) "no section applies"
Expect-File "bin"
Expect-Fail (Ez write Main -target Linux) "a target without an architecture"
Expect-Fail (Ez write Main -target Linux.Amiga) "an unknown architecture"

Set-Location ..\Collide
Expect-Fail (Ez write Main -target Linux.X64) "a key in two sections that both apply"
Expect-Output "both apply to this build"
Expect-Pass (Ez write Main -target MacOS.X64) "the same file where only one applies"
Expect-File "out"

Set-Location ..\Unknown
Expect-Fail (Ez write Main) "a section for an option nothing declares"
Expect-Output "is for the option ``Linx``"

Set-Location ..\Twice
Expect-Fail (Ez write Main) "a key twice in one section"
Expect-Output "is given twice"

Set-Location ..\User
Expect-Pass (Ez write Main -target MacOS.X64) "a declared option that is off"
Expect-File "bin"
Expect-Pass (Ez write Main -target MacOS.X64 -with Demo) "a declared option that is on"
Expect-File "out-demo"
Expect-Pass (Ez write Main -target Linux.X64 -with Editor) "a user option with a system"
Expect-File "out-cache-editor"
Expect-Fail (Ez write Main -with Missing) "an option nothing declares"
Expect-Output "no configuration file declares the option"
Expect-Fail (Ez write Main -with Linux) "a target option given with -with"
