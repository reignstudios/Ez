# Functions

Part of the [Ez language specification](../SPEC.md).

Parameter and return bindings (`ref`, `in`, `out`) are in [Bindings.md](Bindings.md). Type parameters and `def` parameters are described under `def` in the same file. C variadic functions are in [CInterop.md](CInterop.md). Iterators are in [ControlFlow.md](ControlFlow.md).

## Function aliases

- `func addOne(y Int) Int = add(1, y)` forwards a call. Each argument must be a compile-time value or a parameter of the alias. A value-returning alias declares its return type.

## Overloads

Overloads in the same scope, including initializers, cannot differ solely in their numeric value parameter types. Numeric pointers and references retain their distinct types for overload declarations.

## Receivers (`me`)

Carried over from `PLAN_FINAL.md` (decision 3) and `PLAN_FINAL_2_CALLING.md` (section 2).

- `me` is a reference for every type category, including `struct`. Assigning `me.x` in a method changes the caller's value.
- A method that assigns `me`, or calls a mutating method on `me`, is *mutating*. This is inferred from the body.
- A mutating method needs a writable receiver. Calling one on a `const` binding or on a temporary is an error.
- A non-mutating method accepts any receiver.
- Syntax for an intentionally `const` `me` is deferred.

## Operator overloads

`SPEC.md` did not define operator overloads. What it states elsewhere:

- Overloaded operators use their declared return type ([Numerics.md](Numerics.md)).
- Derived types inherit base operators ([Types.md](Types.md), "Inheritance").
- `struct` is planned to be the only category that allows mathematical operators ([Types.md](Types.md)).
- Operator overloads must be total ([Errors.md](Errors.md)).
