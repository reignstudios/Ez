<div align="center">

<picture>
	<source media="(prefers-color-scheme:dark)" srcset="Ez.Brand/EzLogo_Dark.svg">
	<source media="(prefers-color-scheme:light)" srcset="Ez.Brand/EzLogo_Light.svg">
	<img alt="Ez Language: A fast, safe and simple language." src="Ez.Brand/EzLogo_Dark.svg" width="15%">
</picture>

[Website][home] | [Getting Started][start] | [Documentation][docs] | [Discord][discord]

[home]: https://ez-lang.com/
[docs]: https://ez-lang.com/Docs/
[start]: https://ez-lang.com/Docs/GettingStarted.html
[discord]: https://discord.gg/ZAsGekTp3U

</div>

# Ez Language
Ez is a fast, safe and simple programming language. It is strongly typed, compiles to native code through C, and runs without a runtime or garbage collector.

```ez
init main() { IO.print("Hello, World!") }
```

## Highlights

- **Performance-focused design.** The type you declare says how its data is stored, so values stay inline and allocations are batched.
- **Ownership-based memory management.** Every value has one owner and is destroyed deterministically. There is no tracing collector, and no borrow checker or lifetime annotations to satisfy.
- **Built-in entity component system.** `entity`, `aspect` and `all` give data-oriented storage and iteration as language features.
- **Simple, familiar syntax.** A polished set of tried-and-true features, somewhere between low-level systems languages and high-level managed ones.
- **Explicit error handling.** `fail`, `fault` and `fatal`, with no exceptions and no stack unwinding.

## Status

Ez is in active development and not ready for production use. The compiler is written in C# and emits C (GCC, Clang or MSVC); other backends are planned. Windows x64 is the tested platform. Some core features, such as proper `Text` handling, are still missing.

## Documentation

- [`Ez.Design/Overview.md`](Ez.Design/Overview.md): the index of the language design.
- [`Ez.Design/Documentation`](Ez.Design/Documentation): language documentation, starting with [Getting started](Ez.Design/Documentation/GettingStarted.md).
- [`Ez.Design/Specification`](Ez.Design/Specification): the language specification.
- [`Ez.Examples`](Ez.Examples): example programs.

## Repository layout

| Folder | Contents |
|---|---|
| `Ez.Compiler` | The compiler |
| `Ez.Driver` | The `ez` command-line tool |
| `Ez.Library` | The standard library, written in Ez |
| `Ez.Library.C` | The C runtime header |
| `Ez.Tests` | The language test suite |
| `Ez.Examples`, `Ez.Projects` | Example programs and projects |
| `Ez.Design` | The language design: `Specification` and `Documentation`, indexed by `Overview.md` |

## License

See [`LICENSE.txt`](LICENSE.txt).
