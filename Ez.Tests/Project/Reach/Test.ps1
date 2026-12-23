# Only the modules that a loaded module can name are loaded.

Expect-Pass (Ez run Main) "every named module is found"
foreach ($name in "Main", "Kit", "Kit.Tools", "Side", "Deep", "Deep.Inner", "Deep.Inner.Leaf", "Deep.Near", "Split", "Split.Part") { Expect-Loaded $name }
foreach ($name in "Unused", "Kit.Unused", "Deep.Unused", "Assets") { Expect-NotLoaded $name }

# `-reparse` loads them all, and still skips the folder `notes`, which cannot name a module.
Expect-Pass (Ez run Main -reparse) "every module loads"
foreach ($name in "Unused", "Kit.Unused", "Deep.Unused", "Deep.Inner.Leaf", "Split.Part") { Expect-Loaded $name }
Expect-NotLoaded "Assets"
