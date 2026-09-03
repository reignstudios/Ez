# Rules
- Ignore the `Ez.OLD` directory it is deprecated and unused by the current project.

# Notes
- The compiler will eventually be re-written in itself, so follow Ez's 'camelCase' naming convention for variable and function names.
- Parser functions designed to read 'optional' tokens (ie, "detect and parse" else return `null`) should start with `try` (eg `tryParseTypeNode`, `tryParseAttributes`, etc).