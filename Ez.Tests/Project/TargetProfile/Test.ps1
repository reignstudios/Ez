# Sizes come from the profile of the target, and the C that is written asks the C compiler to confirm them.

Expect-Pass (Ez build Main -rebuild) "this machine"
Expect-Text "bin\cache" "EZ_LAYOUT(struct MainPair, MainPair, 8, 4);"

# A C `long` is 8 bytes on Linux. The C is written for that target and not compiled here.
Expect-Pass (Ez write Main -target Linux.X64 -build bin-linux) "another target"
Expect-Text "bin-linux\cache" "EZ_LAYOUT(struct MainPair, MainPair, 16, 8);"

Expect-Fail (Ez write Main -target Linux.RV32 -build bin-rv32) "a target without a profile"
Expect-Output "No profile for the target Linux.RV32"

# Under C11 the alignment is checked as well as the size.
Expect-Pass (Ez build Main -rebuild -C11) "the alignment check"
