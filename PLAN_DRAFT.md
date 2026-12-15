# 1. Validity Conditions.
Given the statement `var x Bool`:
- `x` means "is true". Equivalent to `x == true` in Ez.
- `!x` means "is not true".  Equivalent to `x != true` in Ez.
Given the statement `var x Object?`:
- `x` means "is not null".  Equivalent to `x != nil` in Ez.
- `!x` means "is null".  Equivalent to `x == nil` in Ez.
Given the statement `var x Object!`:
- `x` means "is valid".  Equivalent to `x != nil` in Ez.
- `!x` means "is not valid".  Equivalent to `x == nil` in Ez.
- NOTE: There the examples `x`/`x!=nil` and `!x`/`x==nil` both translate to "is valid" and do `genID` validation in implimentation.

NOTES: In the future we may support suffix `x!` operations as alternatives or replacements to `!x` operators, but since the preffix version already exist in the compiler and matches C & Shaders as well, we'll keep it to move forward. Note that we need to "centralize" the conditions around ALL the "isValid"/"notValid" conditions for boolean and objects regardless, so control-flow logic has one clear path to use however things may evolve in the future around user-code.

# 2. Expression Lowering.
First, we need to impliment expression-lowering for a few reasons:
- Error-handling: We need lowering to properly handle unwind -- Mainly **required** for this, but we also get..
- Struct `me` functions: We want to pass `me` by ref (conceptually) in C and `intout` in the (planned) GLSL/HLSL backend.
- Tuple/Piece optimization: The calling convention of tuple/piece `in`/`out` parameters can change to reference passes (see below).

# 3. Error-handling calling-convensions.
Ez strives to make high-level code as optimized as possible. But we need easy error-handling too. Ideally one flexible enough to model both "callsite failure" (error-codes) AND "auto-raise faults" (exceptions). True "unwind the stack"-exceptions are unappealing due to injected complexity, especially when success-state-return can support BOTH designs in one simple (high-level) design. This has been the subject of internal debate on error-handle over the last few days. I keep trying to find a "one size fits all" solution but in reality what is "fastest" depends on a careful balance of register use, type size and category (model intent). Assuming success-state design is better, we must first support all the "calling convention" tricks which best suite each of it's situations. As far as I can tell, there are effectively 4 patterns to cover all of them. I will **NAME and NUMBER** them here to reference in the code examples below:

0. `[Direct]` -- *Void return type -> bool success state*: The simpliest thing to do-- for 'void' functions which *MIGHT FAIL* --is to just return

1. `[Result]` -- *Return type -> `Result<T>` return type*: A `Result` carries both the type (`item T` payload) and `success Bool` flag. This is the most optimized way to transport SMALL value types which fit-- combine with the `success` flag --into a CPU register. Minimizing stack slots at callsite.

2. `[OutParam]` -- *Return type -> `out t Type` parameter*: Not currently supported in Ez (yet), an `out` parameter would model a safe (`restrict`) pointer to an existing data structure which **MUST** be asigned (in total) before the end-of-scope (similar to `out` return types semantically, but works on external allocations including stack). This is the most optimized way to assign LARGE value types (above register limit) in general as you end up passing around pointers to a single stack copy isntead (still bound by ownership semantics). *MIGHT FAIL* function can simply return a hidden `bool` to pass success/failure (stay within register).

3. `[Sentinel]` -- *Sentinel Pointer*: Use a restricted address (ie `((void*)-1)`) to piggy-back success/failure state onto an existing pointer return-type. This is most optmized for heap types which always deal with pointers on the stack anyways. It's also the least invasive, as the calling-convention matches as-written code and only the call-site has a hidden sentinel-check.

### Calling convention lowering examples (reference):
- `SmallType` is a type SMALLER than the PLATFORM REGISTERS/CACHE-LINE (`T.memSize < sizeof(void*) * 2` -- leaves a bit for bool)
- `LargeType` is a type LARGER than the PLATFORM REGISTERS/CACHE-LINE (`T.memSize >= sizeof(void*) * 2` -- wont fit in regs with bool)
- Assume ALL of the following functions *MIGHT FAIL* (internally) and therefor need calling-convensions adjusted from normal to carry success/failure state independent of normal return type value:
```Ez
piece SmallType { ... }
piece LargeType { ... }
# .. or .. #
tuple SmallType {
	init(a Int, b Num) { ... }
	func me.get() SmallType { ... }
	func me.link() ref SmallType { ... }
	func me.move() out SmallType { ... }
	func me.grab(in t SmallType) { ... }
	func me.give(out t SmallType) { ... }
}
tuple LargeType {
	init(a Int, b Num) { ... }
	func me.get() LargeType { ... }
	func me.link() ref LargeType { ... }
	func me.move() out LargeType { ... }
	func me.grab(in l LargeType) { ... }
	func me.give(out l LargeType) { ... }
}
```
```C
/* Mockup C output. */
struct SmallType { ... };
struct LargeType { ... };
struct EzResult_SmallType { struct SmallType _item; bool _success; }
/* SmallType */
void SmallType(a Int, b Num) struct EzResult_SmallType { ... } // 1. [Result]
void SmallType_me_get() struct SmallType* { ... } // 3. [Sentinel]
void SmallType_me_link() struct SmallType* { ... } // 3. [Sentinel]
void SmallType_me_move() struct EzResult_SmallType { ... } // 1. [Result]
void SmallType_me_grab(struct SmallType _t) bool { ... } // 0. [Direct]
void SmallType_me_give(struct SmallType*restrict _t) bool { ... } // 0. [Direct] -- NOTE: Supports multiple params else 1 wins.
/* LargeType */
void LargeType(a Int, b Num, struct LargeType*restrict __r) bool { ... } // 2. [OutParam]
void LargeType_me_get() struct LargeType* { ... } // 3. [Sentinel]
void SmallType_me_link() struct LargeType* { ... } // 3. [Sentinel]
void LargeType_me_move(struct LargeType*restrict __r) bool { ... } // 2. [OutParam]
void LargeType_me_grab(struct LargeType* _l) bool { ... } // 0. [Direct]
void LargeType_me_give(struct LargeType*restrict _l) bool { ... } // 0. [Direct] -- explicit out param
```
---
```Ez
# Value types.
enum SmallType { ... }
union SmallType { ... }
union LargeType { ... }
# .. or .. #
struct SmallType {
	init(a Int, b Num) { ... }
	func me.get() SmallType { ... }
	func me.move() out SmallType { ... }
	func me.grab(in t SmallType) { ... }
	func me.give(out t SmallType) { ... }
}
struct LargeType {
	init(a Int, b Num) { ... }
	func me.get() LargeType { ... }
	func me.move() out LargeType { ... }
	func me.grab(in l LargeType) { ... }
	func me.give(out l LargeType) { ... }
}
```
```C
/* Mockup C output. */
struct SmallType { ... };
struct LargeType { ... };
struct EzResult_SmallType { struct SmallType _item; bool _success; }
/* SmallType */
void SmallType(a Int, b Num) struct EzResult_SmallType { ... } // 1. [Result]
void SmallType_me_get() struct EzResult_SmallType { ... } // 1. [Result]
void SmallType_me_link() struct SmallType* { ... } // 3. [Sentinel]
void SmallType_me_move() struct EzResult_SmallType { ... } // 1. [Result]
void SmallType_me_grab(struct SmallType _t) bool { ... } // 0. [Direct]
void SmallType_me_give(struct SmallType*restrict _t) bool { ... } // 0. [Direct] -- NOTE: Supports multiple params else 1 wins
/* LargeType */
void LargeType(a Int, b Num, struct LargeType* __r) bool { ... } // 2. [OutParam]
void LargeType_me_get(struct LargeType* __r) bool { ... } // 1. [Result]
void SmallType_me_link() struct LargeType* { ... } // 3. [Sentinel]
void LargeType_me_move(struct LargeType*restrict __r) bool { ... } // 2. [OutParam]
void LargeType_me_grab(struct LargeType* _l) bool { ... } // 0. [Direct]
void LargeType_me_give(struct LargeType*restrict _l) bool { ... } // 0. [Direct] -- explicit out param
```
---
```Ez
object SmallType { ... }
object LargeType { ... }
# .. or .. #
entity SmallType {
	init(a Int, b Num) { ... }
	func me.get() SmallType { ... }
	func me.link() ref SmallType { ... }
	func me.move() out SmallType { ... }
	func me.grab(in t SmallType) { ... }
	func me.give(out t SmallType) { ... }
}
entity LargeType {
	init(a Int, b Num) { ... }
	func me.get() LargeType { ... }
	func me.link() ref LargeType { ... }
	func me.move() out LargeType { ... }
	func me.grab(in l LargeType) { ... }
	func me.give(out l LargeType) { ... }
}
```
```C
/* Mockup C output. */
struct SmallType { ... };
struct LargeType { ... };
/* SmallType */
void SmallType(a Int, b Num) struct SmallType*  { ... } // 3. [Sentinel]
void SmallType_me_get() struct SmallType* { ... } // 3. [Sentinel]
void SmallType_me_link() struct SmallType* { ... } // 3. [Sentinel]
void SmallType_me_move() struct SmallType* { ... } // 3. [Sentinel]
void SmallType_me_grab(struct SmallType* _t) bool { ... } // 0. [Direct]
void SmallType_me_give(struct SmallType*restrict _t) bool { ... } // 0. [Direct] -- explicit out param
/* LargeType */
void LargeType(a Int, b Num) struct LargeType* { ... } // 3. [Sentinel]
void LargeType_me_get() struct LargeType* { ... } // 3. [Sentinel]
void SmallType_me_link() struct LargeType* { ... } // 3. [Sentinel]
void LargeType_me_move() struct LargeType* { ... } // 3. [Sentinel]
void LargeType_me_grab(struct LargeType* _l) bool { ... } // 0. [Direct]
void LargeType_me_give(struct LargeType*restrict _l) bool { ... } // 0. [Direct] -- explicit out param
```

# 4. Error types.
We need an `error` type (or possibly we can use `memory` or `object`). There will be a global (thread-local) freelist of them and therefor an `error` type needs a `next` pointer but NOT a `genID` as weak-reference to errors is illegal. This is why it might be best just to create a `error` type category since it's "like an object" but also "can't have weak-refs". We *COULD* just make an `object Error Object` basetype in `Ez` module and treat that as a special-case for any other objects derived from it. Open to suggestions on this. However, for the sake of clarity lets assume unique type-category for the remainder of this document. It would work like this:
```Ez
# In Ez.ez file there is a root definition..
error Error
{
	var me.kind UIntPtr # Unique per-type -- auto set by compiler.
	var me.next Error* # Next in freelist.
	
	# Debug only (planned):
	var me.line Index
	var me.fileID Index
}
```
```Ez
# ..and error types auto-inherit from `Ez.Error` like `memory`/`object`/`entity` do.
error SetupError
{
	var me.issue Int
	var me.message Text
	init(issue Int, message Text) { ... }
}
error RenderError
{
	var me.code Code
	enum Code {
		InvalidDevice
		InvalidSwapChain
	}
	...
}
```
The C output for `Ez.c` would contain and "invalid address" definition and "freelist error root(s)". These roots **DO** need to be thread-local eventually.. but for now it's acceptable to make a single global variable as a working prototype (threading is planned for AFTER we get work error-handling and control-flow working). Example of C output:
```C
// Ez.c output file might contain a definition for invalid address like this:
static char Ez_sentinel_fail;
static char Ez_sentinel_fault;

// Ez.c output file would include a global (thread-local) freelist pointer.
static EzError* Ez__error; // Pointer to top of error freelist. The `fail ...` action MUST add to this list.
```

## Error handling actions.
- `fail`: Represents a **failure** condtion. It can **NOT** pass **ANY** value beyond the failure state itself and it **MUST** be handled at callsite (or comptime error).
- `fault <error>`: Represents a failure condition. Failures implicitly raise if not handled, but **may** be required to handled before program exit (more details below).
- `fatal <message>`: Represents a non-recoverable error. Prints message to stderr and calls C's `abort()` function skipping exit-proceedures.

### Validity Binary Operator.
Then there are just 2 binary operators to handle all **invalid** and **failure** conditions:
- `??`: A "if **invalid** then .." expression which returns the RHS if the LHS is **invalid**. Examples:
	```Ez
	x = a ?? b
	y = a ?? b ?? c
	```
- `!?`: A "if **fail** then .." expression which returns the RHS if the LHS is **failure**. Examples:
	```Ez
	x = a !? b
	y = a !? b ?? c
	``` 
- `!!`: A "if **fault** then .." expression which handles faults directly or redirections execution around invalid binding. The RHS has strict rules and provides 3 different modes:
	- `x !! fatal ...`, `x !! fault ...`: Routes LHS failure into a different `fatal`/`fault` expression. This **CLEARS** the errors (ignore all) and replaces them with it's own RHS. This is a "catch all" statement which acts as a error funnel.
	- `x !! e Error { ... }`: Handles a specific `error` type raised by a `fault`. All other errors pass through. These can be chained to handle multiple types!
	- `x !! { ... }`: Handles ALL *unhandled* `error` types! This expression **must** come *last* in the chain.
	```Ez
	x = a !! fatal "Crash"
	y = a !! fault "My Fault"
	z = a ?? b ?? c
		!! e SetupError { IO.write("Setup error: %s\n", e.message) return }
		!! e RenderError { IO.write("Render error: %i\n", e.code) return }
		!! { IO.print("Unknown error") return }
	
	# The failure conditions above MUST exit scope, so all variables are valid afterwards.
	var i = x # Valid
	var j = y # Valid
	var k = z # Valid
	```

# 5. Error signals and handling.
First, there needs to be semantic-analyis to detect functions which *may fail* vs ones *do not* fail (this should use/extend the existing control-flow analysis). Functions which *do not fail* are considered **total** and will be referred to as "total" or "successful" paths. They are excempt from call-site error-checks and may (in the future) use more optimzed calling conventions for small types (more below). Error state itself will be type-category specific:
- `object`/`entity` (reference types): Will use "invalid address" (`((void*)-1)` in C) to detect failures.
- `tuple`/`piece` (owning inline types): Will change calling convention! Expressions like `t = MyTuple(...)`/`p = MyPiece(...)` (when those constructors **MIGHT** fail) will have the C calling conventions `bool MyTuple(struct MyTuple* me, ...)`/`bool MyPiece(struct MyPiece* me, ...)` instead. Where the `bool` return-type carries success/failure state and `me` assigns existing memory instead of returning a copy. NOTE: The `in`/`out` conventions for `tuple`/`piece` will also match this so ownership transfer happens via owning pointers. ALSO: Future specilization can be made for small types (less than target cache-line size) can use normal return-type call-convention (to stay in registers), however this is not a priority for this pass.
- `enum`/`union`/`struct` (simple data types) **CONSTRUCTORS** will be required to have **total constructors and functions**. All failures internally are required to be handled there (or `abort`) and calling-convention **ALWAYS** matches as-written Ez syntax (for hot-loop sanity).
- `enum`/`union`/`struct` (simple data types) **FUNCTIONS** which return
### C lowering examples.
Given the following code:
```Ez
# NEVER **fail** OR **fault**:
var a = Xxx(...) # [Default] (small value)
var b = Yyy(...) # [OutParam] (large value)
var c = Zzz(...) # [Default] (heap type)
```
```C
struct Xxx _a;
struct Yyy _b;
struct Zzz* _c;

// Ez: `var a = Xxx(...)`
_a = Xxx(...); // [Default]

// Ez: `var b = Yyy(...)`
Yyy(..., &_b); // [OutParam]

// Ez: `var c = Zzz(...)`
_c = Zzz(...); // [Default]
```
---
```Ez
# MIGHT **fail**:
var g = Iii(...) !? ... # [Result] (small value)
var h = Jjj(...) !? ... # [OutParam] (large value)
var m = Kkk(...) !? ... # [Sentinel] (heap type)
```
```C
struct Iii _g;
struct Jjj _h;
struct Kkk* _z;

// Ez: `var g = Iii(...)`
{
	struct EzResult_Iii __t0 = Iii(...);
	if (!__t0.success) {
		// <-- exit-scope proceedures injected here.
		...; // <-- return or break as as appropriate (may carry boolean or sentinel address).
	}
	else _g = __t0.item; // <-- assign on success.
}

// Ez: `var h = Jjj(...)`
{
	if (Jjj(..., &_h) == NULL) { // Cleanup of `_h` happens inside call on failure path.
		// <-- exit-scope proceedures injected here.
		return ...; // <-- return or break as as appropriate (may carry boolean or sentinel address).
	}
}

// Ez: `var m = Kkk(...)`
{
	struct Kkk* __t0 = Kkk(...);
	if (__t0 == &Ez_sentinel_fail) {
		// <-- exit-scope proceedures injected here.
		return ...; // <-- return or break as as appropriate (may carry boolean or sentinel address).
	}
	else _m = __t0; // <-- assign on success.
}
```
---
```Ez
# MIGHT **fault**:
var x = Aaa(...) # [Result] (small value)
var y = Bbb(...) # [OutParam] (large value)
var z = Ccc(...) # [Sentinel] (heap type)
```
```C
struct Aaa _x;
struct Bbb _y;
struct Ccc* _z;

// Ez: `var x = Aaa(...)`
{
	struct EzResult_Aaa __t0 = Aaa(...);
	if (!__t0.success) {
		// <-- exit-scope proceedures injected here.
		return ...; // <-- return or break as as appropriate (may carry boolean or sentinel address).
	}
	_x = __t0.item; // <-- assign on success.
}

// Ez: `var y = Bbb(...)`
{
	if (Bbb(..., &_y) == NULL) { // Cleanup of `_y` happens inside call on failure path.
		// <-- exit-scope proceedures injected here.
		return ...; // <-- return or break as as appropriate (may carry boolean or sentinel address).
	}
}

// Ez: `var z = Ccc(...)`
{
	struct Ccc* __t0 = Ccc(...);
	if (__t0 == &Ez_sentinel_fault) {
		// <-- exit-scope proceedures injected here.
		return ...; // <-- return or break as as appropriate (may carry boolean or sentinel address).
	}
	_z = __t0; // <-- assign on success.
}
```
---
```Ez
# Error handling via `!!` operator.
var x T = example() # MIGHT fail -- [OutParam] (large value)
	!! e Error1 { ... }
	!! e Error2 { ... }
	!! fatal "crash"
```
```C
struct T _xx;
// Ez: `var x T = example(...) !! ... !! .. !! ...`
{
	if (!example(..., &_x) == NULL) {
		// Check and handle errors on list.
		struct EzError* e = Ez__error;
		struct EzError* p = e; // Previous error for pop.
		while (e) {
			switch (e->kind) {
				case Error1_kind:
					...
					p->next = e->next; // Pop current error.
					Error1__free((struct Error1*)e); // Frree current error;
					return ...;
				case Error2_kind:
					...
					p->next = e->next; // Pop current error.
					Error2__free((struct Error2*)e); // Frree current error;
					return ...;
			}
			p = e; // Update previous.
			e = e->_next; // Move to next error.
		}
		// Ez: `fatal "crash"`
		fprintf(stderr, "crash\n")
		abort();
	}
}
```