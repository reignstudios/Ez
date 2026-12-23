---
title: Error handling
description: Handling failure in Ez with fail, fault and fatal.
nav_order: 7
---

# Error handling

Ez has no exceptions. A function that can go wrong reports it in one of three ways, and the compiler works out which functions can do so.

| Keyword | Use it for | How the caller responds |
|---|---|---|
| `fail` | An expected failure with nothing more to say, such as "not found" | Must handle it on the spot with `!?` |
| `fault` | A failure that carries details in an error value | May handle it with `!!`; otherwise it passes up to the caller |
| `fatal` | A bug or a state the program cannot continue from | Cannot be handled; the program stops |

## `fail` and `!?`

```ez
func half(value Int) Int
{
	if value % 2 != 0 { fail }
	return value / 2
}
```

Every call to a function that can fail must say what happens on failure, using `!?`:

```ez
var x = half(8) !? 0              # use 0 instead
var y = half(n) !? { return }     # or leave
var z = half(n) !? fail           # or pass the failure on
```

Constructors can fail too. A failed `init` cleans up whatever it had built, so you never see a half-made value.

```ez
var mesh = Mesh(device, path) !? {
	IO.print("Could not load the mesh.")
	return
}
```

## `fault`, error types and `!!`

When the caller needs to know what went wrong, declare an `error` type and raise it with `fault`.

```ez
error ParseError
{
	var me.code Int
	init(code Int) { me.code = code }
}

func parse(value Int) Int
{
	if value < 0 { fault ParseError(value) }
	return value * 2
}
```

A fault does not have to be handled where it happens. If you do nothing, it passes to your caller after your local variables have been cleaned up. Handle it with `!!`:

```ez
var result = parse(input)
	!! e ParseError { IO.printf("Bad input: %i\n", e.code) return }
	!! { IO.print("Something else went wrong.") return }
```

Handlers are tried in order. A handler that names an error type catches only that type, and a bare `!! { ... }` catches everything that is left.

## `fatal`

```ez
var config = load() !! fatal "Could not load the configuration."
```

`fatal` prints its message and stops the program immediately.

## Fallbacks with `??`

`??` supplies a fallback when a value is `nil`, `false`, or a weak reference whose target is gone.

```ez
ref found = find(a, id) ?? find(b, id) ?? a
```
