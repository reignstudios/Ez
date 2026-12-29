# Functions

Part of the [Ez language specification](../Overview.md).

Parameter and return bindings (`ref`, `in`, `out`) are in [Bindings.md](Bindings.md). Type parameters and `def` parameters are described under `def` in the same file. C variadic functions are in [CInterop.md](CInterop.md). Iterators are in [ControlFlow.md](ControlFlow.md). Operators are in [Expressions.md](Expressions.md).

## Declarations

```Ez
func add(a Int, b Int) Int      # module function with a return type
{
	return a + b
}

func greet() { IO.print("Hi") } # no return type: returns nothing

struct Counter
{
	var me.x Int
	func me.bump() { me.x = me.x + 1 }   # member function: `me.` before the name
	func me.get() Int { return me.x }
}
```

- `func name(parameters) ReturnType { ... }` declares a function. Each parameter is written `name Type`, optionally preceded by a binding keyword (`ref`, `in`, `def`).
- The return type follows the parameter list and may carry a binding (`ref T`, `out T`). Without one the function returns no value.
- A function declared inside a type with `me.` before its name is a member function and receives the instance as `me`. Without `me.` it belongs to the type's namespace and is called through the type name.
- `return value` ends the function with a result; bare `return` ends a function that returns nothing.
- Functions can be used before their declaration in the module.

## `@inline`

- `@inline` after the parameter list and result of a function asks that every call of it is replaced by its body: `func me.dot(v Vec3) Num @inline { ... }`. It is written on a `func`, an operator or an `init` that has a body. It changes nothing in what the function means or in what the compiler checks.
- **Errors**: `@inline` on a C function (`@C`), on an iterator (which is always part of its loop), or on a function without a body, such as one a `trait` declares.
- **A function cannot reach itself through `@inline` functions only**: `even` calls `odd` calls `even`, all `@inline`, is an error that names the chain. A chain with one function that is not `@inline` is allowed.
- A function without `@inline` may still be inlined: that is left to the C compiler. How each form is written in C, and what a C compiler does with it, is in [CallingConventions.md](CallingConventions.md), "Inlining".

## Function aliases

- `func addOne(y Int) Int = add(1, y)` forwards a call. Each argument must be a compile-time value or a parameter of the alias. A value-returning alias declares its return type.

## Overloads

Functions in one scope may share a name when their parameter lists differ, as `IO.print(message Text)` and `IO.print(message const C.Char*)` do. Initializers overload the same way. A function written twice in one scope with the same name and the same parameters is an error, which names both; the files of a module are one scope.

Overloads in the same scope, including initializers, cannot differ solely in their numeric value parameter types. Numeric pointers and references retain their distinct types for overload declarations. A `Bool` is not a number ([Numerics.md](Numerics.md), "`Bool`"), so a `Bool` parameter beside a number parameter makes two overloads: `show(value Bool)` and `show(value Int)` may both be declared.

## Receivers (`me`)

- `me` is a reference for every type category, including `struct`. Assigning `me.x` in a method changes the caller's value.
- A function requires a body. The two exceptions are a C function (`@C`) and a function declared in a `trait` ([Types.md](Types.md), "`trait`").
- A method that assigns `me`, or calls a mutating method on `me`, is *mutating*. This is inferred from the body.
- A mutating method needs a writable receiver. Calling one on a `const` binding or on a temporary is an error.
- A temporary is a receiver for any other function: the result of a call (`make().length()`), of an operator (`(a - b).length()`), or a value a type makes (`Vec3(1.0, 2.0, 2.0).length()`).
- A non-mutating method accepts any receiver.
- Syntax for an intentionally `const` `me` is deferred.

## Operator overloads

See [Expressions.md](Expressions.md), which also covers the index operator (`func me [](index Count) T`) and the index setter (`func me []=(index Count, in item T)`).

## Steps: `step`

A `step` names a part of a function that is written elsewhere in the module. It lets one file say where another may add to a function: a generated `init` leaves a step for what only the person can write.

```ez
object Thing
{
	var me.mesh Mesh                    # No default.

	init()
	{
		step setup @required            # The program does not build without its body.
		step ready @optional
	}

	func me.update() { step moved @optional }
	func count() Int { step counted @optional  return 3 }
}

impl Thing                              # In another file of the module, as a rule.
{
	step me.setup { me.mesh = Mesh(3) }
	step me.update.moved { }
	step count.counted { }
}
```

- **The point.** `step name @optional` or `step name @required` is a statement at the top of the body of a function: an `init` of a type, a function of a type with or without `me`, a function of a node, or a function of a module. It is not written inside a branch, a loop or another block. A name is used once in a function.
	- One of the two is written, so the place says what it expects. `@optional`: without a body nothing happens there. `@required`: leaving the body out is an error, which says what to write.
	- **Every function of one name has the same steps**: when one overload has a step, each overload has it, and so has each `init` without a name. A call then runs the step whichever one is chosen.
- **The body** names the step by its function, as the function is written:

	| Function | Body |
	|---|---|
	| `init(...)` | `step me.name { ... }` |
	| `init load(...)` | `step me.load.name { ... }` |
	| `func me.update(...)` | `step me.update.name { ... }` |
	| `func count(...)` in a type or a module | `step count.name { ... }` |
	| `func it.fill(...)` in a node | `step it.fill.name { ... }` |

	- It is written where the function could have been: in the type or an `impl` of it in the type's module, in the node or an `impl me.path { }`, or in the module for a function of the module.
	- A step is written once: a second body is an error that names both. A body that no function has a step for is an error.
	- Each function of the name gets the body.
- **Meaning.** The statements of the body are read as statements of the function, where the `step` is. So the body does what the function may do there, and is checked as part of it:
	- In an `init`, it assigns fields, also one that has no default, and the field then counts as assigned ([Construction.md](Construction.md)). It may `fail` where the `init` may.
	- It uses `me` (and `it` in a node), what the type or module has, and the parameters of the function. With overloads, a parameter it uses must be one that each of them has.
	- It does **not** use a local of the function, and it does not `return`: both are errors. The two are written apart, and neither depends on a name the other chose.
	- A local the body declares is a local of the function from there on, so it must not have the name of one the function declares.
- **Nothing calls a step.** It has no name outside its function, and cannot be called, passed or taken.
- **Cost.** None. A step that is written is the statements themselves, with no call. An optional step that is not written is nothing.
- `step` is a keyword only in these two places. Elsewhere it is a name, so a variable may be called `step`.
