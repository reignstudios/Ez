# Rain examples

Each folder is one program. Build and run it from inside its folder:

```
ez run <Name>
```

`<Name>` is the name of the folder's `.ini` file: `Demo` in `Shapes`, `Game` in `Astroids`, `Physics`, `Hello`, `Planet` in `Planets`, `Fleet`, and `Skinning` in `Animation`.

## Shaders

The examples load compiled shaders from `bin/Shaders` at run time. `ez` does not build them. Run `scons` in the example's folder to compile its shaders into `bin/Shaders`:

```
scons
```

Do this once per example, and again after a shader source changes. `bin` is not in the repository, so a fresh checkout has no shaders.

**If an example stops at startup with `Unhandled fault: Problem`, the shaders are missing: run `scons` in its folder.** Do not copy shaders from another example's `bin`.

`Animation` (`Skinning`) is a console program: it prints the animation data it read and exits.
