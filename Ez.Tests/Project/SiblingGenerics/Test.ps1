# Two programs in one folder do not see each other's use of a library generic,
# and each has its own cache folder.

Expect-Pass (Ez run Main) "Main builds"
Expect-Pass (Ez run Other) "Other builds"
Expect-File "bin\cache\Main\build.ini"
Expect-File "bin\cache\Other\build.ini"
Expect-Text "bin\cache\Other\C\src" "EzList_CFloat"
Expect-NoText "bin\cache\Main\C\src" "EzList_CFloat"
Expect-Text "bin\cache\Main\C\src" "EzList_CIntsInt32"
Expect-NoText "bin\cache\Other\C\src" "EzList_CIntsInt32"
