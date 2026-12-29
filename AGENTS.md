<!-- ez:begin -->
# Ez guide

Ez looks up its own rules. Run `ez guide` first, in place of a search of the design files:

- `ez guide <term> -text` prints the rules of a term: the sections of the specification that hold them, word for word, so no file needs to be read or searched. Above them it names the page that explains the term (`Docs`), each section with its lines (`Spec`) and where the compiler handles it (`Code`). Without `-text` it prints only those references.
- A term is a plain word: `ez guide struct -text`, `ez guide weak -text`, `ez guide autoCast`. Never type a symbol or an `@`, since a shell changes them. `ez guide` alone lists every term beside the symbol it stands for (`weak` is `T!`, `handleFail` is `!?`).
- `Invalid Term` means there is no such term. The `Near` line under it names the closest ones.
- A compiler error may end with a line `GUIDE: ez guide <term>`. Run that command before you change the code: it leads to the rule that was broken.
- `Spec` holds the rule and is final. `Docs` explains it with one example that compiles.
<!-- ez:end -->

# References
- The block above is the one `ez init` writes, word for word (`Ez.Driver/Init.cs` holds it, and `ez guide -check` compares). Change it there first. In this repository `Code` in the output of `ez guide` names where the compiler handles the term.
- Read `Ez.Design/Overview.md` for the official Ez language design. It is an index of both the specification and the documentation.
- The rules live in `Ez.Design/Specification/`, one file per feature category (types, bindings, ownership, memory, errors, and so on).
- The user-facing documentation lives in `Ez.Design/Documentation/`, one page per feature in nine folders. It is also the source for the website.
- The terms of `ez guide` live in `Ez.Design/Terminology/` (format in its `README.md`). A record holds references and never a rule.
- **A new feature is not done until `ez guide` finds every word of it.** In the commit that adds it:
	- Each new keyword, attribute, configuration key, command, documentation page and named concept gets a term, or an `Also` on the term it belongs to. An attribute gets a term of its own with its `Sign` (`@required`), also when it only goes with one keyword.
	- List the words a reader could type for it: each word the feature adds to the language, the name in each error message it raises, and what other languages call it. Run `ez guide <word>` for each. `Invalid Term`, or the term of something else, is a gap: fix it then.
	- When a word is already the name of another term (`optional` is `T?`), put the new term in the `See` of that one.
	- A new attribute or keyword also gets its row in `Documentation/AttributeIndex.md` or `KeywordIndex.md`.
	- `ez guide -check` must pass.
- When `ez guide` sends you to the wrong place (a section that does not hold the rule, a missing `Also`, a stale `Code` file, a `GUIDE:` line that names the wrong term), fix the record or the error in the same piece of work, and say in your report what you corrected.
- **Write every rule in the specification, once.** A documentation page gives intent, one compiling example and limits at a glance, and links to the specification section that holds the rules; it never restates or adds a rule. Change the specification first, then the page, in the same commit.

# Testing
- Keep `Ez.Tests` focused on Ez language features.
- When changing `Ez.Compiler`, `Ez.Driver`, `Ez.Library` or `Ez.Library.C` use `ez suite <TestName>..` to verify using individual related tests during development. It runs pass, fail and project tests by name, on every system (`Ez.Tests/README.md`).
- `Ez.Tests/Project` holds tests of what the driver does around a program (which modules it loads, what it writes to `bin`). Each is a folder with a `Test.txt` of steps.
- Run the full suite (`ez suite`) at the end **if** `Ez.Compiler`, `Ez.Driver`, `Ez.Library` or `Ez.Library.C` have changed. Skip it if only the Design, Documentation, Examples or Projects have changed.

# C# Notes
The compiler will eventually be ported to Ez. So follow Ez's `camelCase` naming convention for variables/function and prefer simple common code idioms to C#-specific sugar. Examples:

- Prefer a `switch` statement with explicit assignments over a switch expression.
- Use `if (array != null)` before iterating a nullable collection rather than `foreach (... in array ?? [])`.
- Prefer a simple loop over a LINQ chain such as `.Where(...).Select(...)` when the loop is easy to follow.

### Parser
Parser functions designed to read 'optional' tokens (ie, "detect and parse" else return `null`) should start with `try` (eg `tryParseTypeNode`, `tryParseAttributes`, etc).
