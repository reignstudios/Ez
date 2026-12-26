# References
- Read `Ez.Design/Overview.md` for the official Ez language design. It is an index of both the specification and the documentation.
- The rules live in `Ez.Design/Specification/`, one file per feature category (types, bindings, ownership, memory, errors, and so on).
- The user-facing documentation lives in `Ez.Design/Documentation/`, one page per feature in nine folders. It is also the source for the website.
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
