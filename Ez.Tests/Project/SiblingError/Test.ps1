# A file that nothing reaches is not read, so its errors do not stop the build.
# `-reparse`, and with it `check`, reads every file.

Expect-Pass (Ez run Main) "the build reads only what Main reaches"
Expect-NotLoaded "Broken"
Expect-Fail (Ez build Main -reparse) "-reparse reads every file"
Expect-Fail (Ez check Main) "check reads every file"
