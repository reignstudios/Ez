# References
- Read `Ez.Design/Overview.md` for the official Ez language design. It is an index of both the specification and the documentation.
- The rules live in `Ez.Design/Specification/`, one file per feature category (types, bindings, ownership, memory, errors, and so on).
- The user-facing documentation lives in `Ez.Design/Documentation/`, which is also the source for the website. Keep it in sync with the specification.

# Rules
- Keep `Ez.Tests` focused on Ez language features.
- Run the full suite (`Ez.Tests\Run-All.bat`) at the end only if `Ez.Compiler` or `Ez.Driver` changed. Skip it for design and documentation changes.
- When changing `Ez.Compiler` or `Ez.Driver`, use `Ez.Tests\Run-Pass.bat <TestName>` or `Ez.Tests\Run-Fail.bat <TestName>` to verify individual tests during development.

# Notes
- The compiler will eventually be re-written in itself, so follow Ez's `camelCase` naming convention for variable and function names.
- Parser functions designed to read 'optional' tokens (ie, "detect and parse" else return `null`) should start with `try` (eg `tryParseTypeNode`, `tryParseAttributes`, etc).

# Compiler C# Style
The compiler will eventually be ported to Ez. In new or changed compiler code,
prefer straightforward C# that translates directly: named types for structured
results, explicit null checks before use, and ordinary loops and statements.

- Use `if (items != null)` before iterating a nullable collection rather than
  `foreach (... in items ?? [])`.
- Prefer a `switch` statement with explicit assignments over a switch expression.
- Prefer a simple loop over a LINQ chain such as `.Where(...).Select(...)` when
  the loop is easy to follow.

Use judgment: keep a C# idiom when replacing it would add substantial
boilerplate or obscure the logic. Don't rewrite unrelated code just to match
this guidance.
