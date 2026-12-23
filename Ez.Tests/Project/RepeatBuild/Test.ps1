# A build with nothing changed writes nothing: no cache file, no C file, no object, no executable.

Expect-Pass (Ez build Main) "first build"
$before = Get-FileTimes "bin"
Expect-Pass (Ez build Main) "second build"
Expect-SameFiles $before (Get-FileTimes "bin") "the second build wrote nothing"

# A program that is run writes nothing either.
Expect-Pass (Ez run Main) "run"
Expect-SameFiles $before (Get-FileTimes "bin") "a run wrote nothing"
