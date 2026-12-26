# `$Name` in the source is the value of `Name` in `[Defs]` of the module's configuration file.

Set-Location App
Expect-Fail (Ez check Main) "a name only an option gives"
Expect-Output '`$Mode` has no value for the target'

Expect-Pass (Ez run Main -with Demo) "values for this machine"
Expect-Output "limit 8 small 100 score 7 half 0.5 on true low -3 zero 0"
Expect-Output "system windows mode demo other other"

# For another target the C is written and not compiled: the value read shows in the C.
Expect-Pass (Ez write Main -with Demo -target Linux.X64 -build bin-linux) "values for another target"
Expect-Text "bin-linux\cache" '"linux"'
Expect-NoText "bin-linux\cache" '"windows"'

Set-Location ..\Bad\Missing
Expect-Fail (Ez check Main) "a name with no value"
Expect-Output '`$Nothing` has no value for the target'

Set-Location ..\Long
Expect-Fail (Ez check Main) "a value that is an expression"
Expect-Output "Sum = 1 + 2"

Set-Location ..\Generic
Expect-Fail (Ez check Main) "a value with generic arguments"
Expect-Output "ListType = List"

Set-Location ..\Lower
Expect-Fail (Ez check Main) "a lowerCase name"
Expect-Output "UpperCase name"

Set-Location ..\Key
Expect-Fail (Ez check Main) "a lowerCase key"
Expect-Output "UpperCase word"

Set-Location ..\Reserved
Expect-Fail (Ez check Main) "the reserved words"
Expect-Output "is reserved"

Set-Location ..\Twice
Expect-Fail (Ez check Main) "a name in two sections that both apply"
Expect-Output "Sum"
