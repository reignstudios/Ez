# References
- Read `SPEC.md` for the official Ez language design, type categories, and ownership/memory rules.

# Rules
- During development, use `Ez.Tests\Run-Pass.bat <TestName>` or `Ez.Tests\Run-Fail.bat <TestName>` to quickly verify individual Pass or Fail tests.
- Run `Ez.Tests\Run-All.bat` once at the end of a task to verify all Pass and Fail tests succeed before finishing.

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
