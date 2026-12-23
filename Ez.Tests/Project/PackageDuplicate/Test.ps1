# A top-level module name belongs to one package.

Set-Location App
Expect-Fail (Ez build Main) "two packages give Shared"
Expect-Output "found in two packages"
Expect-Fail (Ez check Main) "also with every module loaded"
Expect-Output "found in two packages"
