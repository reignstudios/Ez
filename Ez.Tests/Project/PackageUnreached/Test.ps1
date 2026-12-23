# The `.ini` of a module is read when the module is loaded. A package named only there is not loaded before.

Set-Location App
Expect-Pass (Ez run Main) "Main builds"
Expect-NotLoaded "Extra"
Expect-NoOutput "PackageUnreached\Lib"

Expect-Pass (Ez run Extra) "Extra reaches the package"
Expect-Output "PackageUnreached\Lib"
Expect-Loaded "Thing"
Expect-NotLoaded "Unused"

Expect-Pass (Ez run Main -reparse) "every package loads"
Expect-Loaded "Thing"
Expect-Loaded "Unused"
