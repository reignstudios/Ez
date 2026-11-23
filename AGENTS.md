# References
- Read `SPEC.md` for the official Ez language design, type categories, and ownership/memory rules.

# Rules
- During development, use `Ez.Tests\Run-Pass.bat <TestName>` or `Ez.Tests\Run-Fail.bat <TestName>` to quickly verify individual Pass or Fail tests.
- Run `Ez.Tests\Run-All.bat` (or `Ez.Tests\Run.bat`) once at the end of a task to verify all Pass and Fail tests succeed before finishing.

# Notes
- The compiler will eventually be re-written in itself, so follow Ez's `camelCase` naming convention for variable and function names.
- Parser functions designed to read 'optional' tokens (ie, "detect and parse" else return `null`) should start with `try` (eg `tryParseTypeNode`, `tryParseAttributes`, etc).
