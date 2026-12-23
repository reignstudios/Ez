# Plan notes

Notes written while implementing [PLAN_ACCESS.md](PLAN_ACCESS.md) and [PLAN_TEXT_FINAL.md](PLAN_TEXT_FINAL.md): judgement calls, things that differ from the plan, and questions to review. Newest phase last.

## Access A1: `const` in conversions

- **The C declarations were already right.** The plan expected about half of the character-pointer `@extern` declarations to need `const`. Every remaining plain `Char*` parameter in `Ez.Library` and the project wrappers is a buffer the C function writes (`sprintf`, `fgets`, `setbuf`, ...). The only fixes were the two `SDL.log` overloads.
- **`const` is deep through members and elements.** `scene.meshes[0]` is `const` when `scene` is a `const Assimp.Scene*`. This follows the existing rule ("nothing can be mutated through a `const` binding at any pointer depth") and it made a raw index reach through its receiver the way an index operator already did. Cost: the Assimp users in Rain (`Astroids/Game.z`, `Animation/Skinning.z`) now declare their borrows `const` (17 lines).
- **A copy is not a drop.** `var n Int = items[0]` and a `struct` copied by value are accepted. Known holes, listed in `TypeMarks.md`: a `const` struct that holds a plain pointer hands that pointer out when copied, and a function called on a `const` value can return a borrow that is not `const` (there are no `const` functions; only the mutating-receiver check exists).
- **Variadic arguments are not checked**, since a `...` slot has no declared type.

## Access A2: `@unsafe` code and the `const` cast

- `func` and `init` already parsed attributes, so `@unsafe` on them needed no parser change. **`fini` now takes attributes too** (`fini() @unsafe { ... }`), because `Text`'s finalizer has to cast its buffer to free it. The plan lists only `func` and `init`.
- "`@unsafe` code" means the body of the marked function. It is not inherited by nested types or by callees.
- A cast of a `const` value to a non-pointer value (`Int::constValue`) is a copy and stays legal everywhere.
- The `me` rule for an `@unsafe` `init` (`PLAN_ASSIGNMENTS.md`, section 10) is not built: nothing in either plan uses it yet. The attribute it would test is in place.

## Access A3 and A4: field access

**The count** (tests, examples, Rain, the library wrappers; before enforcing):

- Rejected by the rule: **10 writes**, all assignments from Rain example programs to fields of three Rain aspects (`Place3D.position`, `Place3D.basis`, `Scale1D.value`, `MeshInstance3D.resource`).
- Sibling writes, which A1 of the plan would reject if siblings were tightened: **5**. Four are in the Astroids example (`Game.Laser` and `Game.RockDust` write `Trail.elapsed` and `Trail.remainder` of `Game.SmokeTrail`), one is a test (`GlobalInitializer` writes a global of `GlobalInitializerSource`).
- Nothing in `Ez.Library`, `Ez.Tests` or `Ez.Examples` was rejected.

Decisions made:

- **The Rain aspect fields are marked `@public`** (`Place3D`, `Scale1D`, `Scale3D`, `Motion3D`, `MeshInstance3D.resource`). **Question:** should the fields of an `aspect` be `@public` by default, like `struct` and `union`? They are plain ECS data and every one that was hit needed the attribute. I kept to the plan (only `struct` and `union`).
- **"Sibling" includes modules nested in a sibling**, on the principle that children see what their parents see. A module *above* the declaring module is "everyone else".
- **A base type's fields follow the same table.** A derived type in another family cannot assign an inherited field. Nothing in the repository does this.
- **A `tuple` field follows the unmarked row**, not the `struct` default. Nothing was hit.
- **Borrowed parameters.** The plan says passing a field to a `ref` parameter is a write when the function writes it. `MutationAnalysis` now tracks parameters as well as `me`: a parameter that borrows inline storage is "changed" when the function assigns into it, calls a mutating function on it, takes a field out of it, or passes it on to a function that changes its parameter. A function without a body (C) is assumed to write any borrow that is not `const`. As a side effect a method that passes `me` to such a function now counts as mutating.
- **Two things beyond the plan's list of writes**, both needed to make `Text` actually safe: taking the address of a field into a pointer that is not `const` is a write, and a `ref` local bound to a read-only field is itself read-only (so is a loop variable yielded by reference from an inline collection). Without these, `ref c = name.count` followed by a store through `c` would bypass the rule.
- **Known hole:** a function can return a borrow of an inline field, and its caller can write through the result. Closing it needs either `const` returns (which cascade) or a per-function "returns a borrow of parameter N" fact.
- **`a.items[0] = x` through a plain pointer field is allowed**, as the plan says (it reads `items`). So the item arrays of `List`, `Many` and the others can be written from outside through `list.items[i]`. Making those fields `@hidden`, or `const` with an `@unsafe` cast inside the collection, would close it. Not done: it is outside both plans.
- **Fix found on the way:** a cross-module `impl` on a type that has fields crashed the compiler (`Module.addUsedTypeDefine` ran before the fields were resolved). `Text` phase 6 depends on this working.
- **Open question A2 of the plan** (may an `@autoInit` constructor in another module assign the type's fields): implemented as recommended, it may not.

## Text phase 1: assignment rules

- **The silent case.** `r = v` on a `ref` of a value type used to store through. When `v` is not a place (`r = r + 5`) the compiler now reports it and names the `r[] = ...` spelling. When `v` *is* a place (`burst = rock.center`) the line still compiles and now re-aims the `ref`, which is a silent change of meaning. I found those with a temporary report of every re-aim across the tests, examples and projects, and removed the report afterwards. The result was exactly the plan's count: four lines in Astroids `updateHits` (two of them silent) and four test lines. Code outside this repository written against the old rule has no such warning.
- **`x[]` receivers.** A `ref` local, a `ref` or borrowed parameter, a `ref` field and a by-reference loop variable. Not yet a call result (`list.at(i)[] = v`); assign the call's result to a `ref` first.
- **`r[] = value` on a `ref` to a `piece`** drops the old value and requires a fresh owner. In a generic body where the type is a parameter the drop is not emitted yet.
- **A borrowed parameter is re-aimed too** (`func f(p Piece) { p = q }`), since it is a `ref` in all but name.
- **Lifetime check added:** a `ref` local cannot be re-aimed at a local of an inner scope. The same hole exists today for a `ref` of a heap type and is not closed by this change.
- **Access:** a `ref` that is re-aimed at a field its module cannot write becomes read-only for the whole function (it is not flow-sensitive).
- **Casts.** `UIntPtr::p` and `UIntPtr::(p[])` already behaved as the plan says. `Int*::a[1]` used to cast the element's *value* to a pointer; it now yields the element's address, which happens whenever the operand is a place of exactly the pointee's type.
- **`p += 1` on a `T*`** is unchanged and not covered by the new error (the plan only names `ref`). Worth a look: it should probably be an error as well, suggesting `p[] += 1`.

## Text phase 2: `copy` on `piece` and `tuple`

- **Question F1, the shape of a user-written copy.** Implemented as `copy() { ... }` with no parameters, running on the **new** record after the compiler has copied every field from the source (the "postblit" shape). The source is "available" in the sense that the new record's fields still hold its values: a pointer field holds the source's pointer until the body replaces it. For `Text` this makes the copy one line (count the shared buffer). It cannot read a source field *after* overwriting the same field in `me`, which a local variable solves. If you would rather have the source as a named parameter (`copy(from Text)`), it is a small change in `parseCopyKeyword` and `injectCopyFuncDefAndCode`.
- **Gotcha 7 (`ref` to a record that moves).** Instead of blocking the `take`, the *use* of the `ref` after the move is the error ("it refers to `a`, whose value was moved or freed"). That allows `ref r = a ... take a` when `r` is not used again, which blocking the `take` would reject. The set of things a `ref` was aimed at is per function and not flow-sensitive, so a `ref` re-aimed at something valid after the move is still rejected; declare a new `ref` there.
- The check also fires for `free a` followed by a use of the `ref`.

## Text phase 3: the `Text` piece

- Written in Ez in `Ez-Text.z` as `NewText` until phase 4 switches the name. The header is `struct TextHeader { capacity UInt32, refs Int32 }`, reached from `string` by pointer arithmetic in `@unsafe` helpers (`textHeader`, `allocTextBuffer`). These two helpers and `TextHeader` are module-level names in `Ez` because functions have no access attribute yet; they could move behind one later.
- **`append` is a public function** (`s.append(x)`), because the `+=` lowering needs something to call and a function cannot be hidden. It has exactly the meaning of `s += x`: it replaces the value in the record `s`, in place only when `s` is the sole holder. It never writes a buffer another record holds, so it does not break immutability, but it is a "mutating function" in the compiler's sense.
- The append shortcut grows by doubling. Not benchmarked, as the plan says.
- `Text(capacity)` builds an empty text with reserved room. Phase 5 uses it for the n-ary concatenation.
- The empty text's characters come from `Ez_text_empty()` in `Ez.h` (a function-local static), so there is one per C file that uses it. Nothing compares the pointer.
- **Compiler fix on the way:** reading a field through a pointer returned by a function of another module (`textHeader(s.string).refs`) did not emit the struct's layout in the using module's C file. A call now registers the type a returned pointer refers to.

## Text phase 4: literals, conversions, the old `Text` is gone

Done as planned: `Text` is the counted piece, literals are static `EZTEXT` records (one per distinct literal per C file), a literal with a `C.Char` pointer target stays a bare C literal, conversions are one-way, `@toParam`, and `==`, `!=` and `match` compare the count and then `memcmp`.

Judgement calls to review:

- **An unmarked `piece` or `tuple` return is now really a borrow.** The specification already said so, but the compiler returned such a value by copy. `func describe() Text { return "one" }` needed it, so the return is now the address of the storage, like a `ref` return. With it comes a new error: returning a borrow of a local of the function ("Cannot return a borrow of the local ..."). Nothing in the tests, examples or projects relied on the old behaviour.
- **Nothing may write a literal.** A `ref` aimed at a literal (`ref x = "A"`), and a literal used as an argument or receiver, are rejected when the function changes that parameter or `me` ("Cannot change a text literal ..."). The check follows a `ref` only when it is aimed at a literal directly. A `ref` aimed at one through another `ref`, or a literal passed down two calls, is not followed. With immutable text nothing in `Text` except `append` changes a record, so this is narrow, but it is a hole until `append` moves to `TextBuilder` or becomes private.
- **`C.Char*` and `C.Char[]` still convert to each other.** That rule used to come from the `Text` special case. I kept it for the two C kinds, because the C libraries rely on it.
- **A global `Text` given no value is the empty text** (`EZTEXT_EMPTY_INIT`), so `string` is never `nil`. A global initialized with a literal uses `EZTEXT_INIT`. A global initialized with `Text(...)` is still rejected like every constructor call in a global.
- **A `def value Text` generic argument can be returned as a borrow.** `Pass/Generics/GenericValues.z` returns one from a function with a `Text` return. It stands for a literal, so I allowed it.
- **`IO.print` and `IO.write` take `const C.Char*`.** A `Text` converts on the way in, and a literal stays a bare C literal, so the generated C for these calls is unchanged.
- **Migration**: `me.name = name` became `me.name = copy name` at 5 sites in the examples and 1 in the library (`Problem`). In Rain, the 18 `C.Char*` parameters and fields that only read a string became `const C.Char*`, since a `Text` does not convert to a writable C string.
- **The Assimp example (`Rain/Examples/Animation/Skinning.z`) keeps its path as a `const C.Char*`.** With `var path = "..."` it owns a `Text`, which makes it use module `Ez`. `Ez.c` holds the generic specializations of every loaded package, so it pulled in `Rain` and `SDL`, and the link failed because that example links only Assimp. This is an old weakness that the new `Text` exposes, not a `Text` bug. It is on `TODO.md`. **Any program on the Rain package path that uses `Ez` without linking SDL3 will hit it.**
- A text literal now has members (`"abc".count`). Before, a literal on the left of a `.` was an internal error.
- Not done here, as planned for later phases: `+` (phase 5), implicit conversions from numbers (phase 6), the element-borrow check and the documentation page (phase 7).

## Text phase 5: concatenation and temporaries

Done: `+` chains with one buffer per chain, compile-time folding of literals, `+=`, new operands dropped by the chain, a new text as an argument to a borrowing parameter, and `ref x = a + b` with a hidden `var`. `Pass/Text/TextConcat.z` and `Pass/Text/TextTemporaries.z` check the buffer size, the folding, and that every temporary is dropped exactly once on `return`, `break`, `fail` and `fault` (through the count of a shared buffer).

How it is built, since the plan left that open:

- A chain is lowered as `Text()`, then `reserve(total)`, then one `append` per operand. `reserve` is a new library function. I did not add a dedicated n-ary concat function, because `append` into a buffer of the right size already copies without growing.
- **`+=` with several operands appends them one by one** (`s += a + b` is two appends, no temporary). When an operand after the first could be the target itself (`t += "-" + t`), the right side is built first and appended as one value, which costs one more buffer. Literals and new texts never alias, so they always take the direct path.
- **An adjacent pair of literals is joined as C adjacent literals** (`"a" "b"`), which keeps escapes like `"\x1" + "f"` apart. The folded literal is its own entry in the literal table.

Judgement calls to review:

- **`==` and `!=` also take a new text as an operand** (`a + b == c`). The plan listed only `+`. Without it a comparison of a chain was an error about an unowned result.
- **A lent argument is dropped when the call returns, not at the end of the statement.** The plan says "to the end of the statement". Since a call that returns a borrow is refused, nothing can still refer to it, so the earlier drop is safe and frees sooner. Tell me if you want the literal reading.
- **"Returns a borrow" means**: a `ref` or unmarked `piece`/`tuple` result, a raw pointer, or a tuple with a `ref` field. A returned heap reference (`object`) is allowed, since a heap instance cannot hold a reference to a temporary. A function that stores a raw pointer to the text's characters into something that outlives the call is not caught, as with any pointer handed out.
- **A new text is still not a receiver** (`(a + b).count`, `Text(raw).isEmpty()`). The plan did not ask for it. It reports the usual unowned-result error.
- **`text += x` on a borrowed parameter** follows the assignment rules of phase 1: a `Text` parameter is a `ref`, so it is written `text[] += x`.
- The hidden owner of `ref x = ...` is named `ez_owner_N`. It is an ordinary `var` to the ownership analysis, so `return`, `break` and failure exits drop it through the existing scope-exit lists.
- The exception is hard-wired to `Text` (`BinaryOperator.isFreshText`). The plan's `@autovar` attribute is the place to generalize it.

## Text phase 6: `impl` visibility and `@autoInit` conversions

Done: the `impl` visibility rule of `PLAN_MODULES.md` 3.5, `@autoInit` constructors, the implicit construction sites, and library conversions for `Char`, the integers and `Num32`/`Num64`. Tests: `Pass/Modules/ImplVisibility.z`, `Pass/Text/TextConversions.z`, and Fail tests `ImplNotVisible`, `ImplNamedOnly`, `ImplPathNotCarried`, `ImplInitUnmarked`, `ConversionNotVisible`, `ConversionUnmarked`, `ConversionNoChain`, `AutoInitTwoParameters`, `TextAddUnconverted` (which replaces `TextAddNumber`). Only the visibility rule of the module plan was done; the rest of `PLAN_MODULES.md` is untouched.

How it is built:

- Extension members still live in the type's scope. Lookups filter them by where the name is written (`ExtensionAccess` in `ImplBlock.cs`): the scope chain is walked for the extending module and for `using` of it, then the receiver path is checked.
- A conversion call is inserted during resolution (`AutoInit.cs`), so ownership, temporaries and lowering see an ordinary constructor call.

Judgement calls to review:

- **`Text(capacity)` is gone.** With `Text(value Int)` as a conversion, `Text(16)` would have been ambiguous, and it now means the text "16". Reserve with `var s = Text()` then `s.reserve(16)`. Phase 7's `TextBuilder` is the better home for capacity.
- **`Bool` has no conversion.** `Bool` and `Char` are the same C type, so `init(value Bool)` and `init(value Char)` produce the same C function name and collide. This needs either a real `Bool` type or parameter-type names from the Ez alias in the mangled name. A `Bool` is refused rather than written as a character.
- **Which integer conversion is used**: the library has `Int32`, `Int64`, `UInt32`, `UInt64`. An alias of the same layout uses them directly (`Int`, `UInt`, `Count`). Other widths (`Int8`, `Byte`, `Index`) widen to the 32 bit form of their sign. A bare literal uses its inferred type (`Int32`, or `Int64` when it does not fit).
- **`Num` prints with `%g`** (six significant digits, `0.5`, `2.25`, `1e+06`). The plan did not fix a format. Say if you want fixed decimals or a round-trip form.
- **Constructor overloads are now ranked.** Before, the first matching `init` won, and an `Int64` argument matched `init(value Int32)`. Now an exact numeric type wins, then the same layout, then the first match, and a value given to a pointer parameter ranks last (`Text(letter)` picked `init(cstring)` by taking the character's address). This applies to constructors only, not to ordinary overloaded functions.
- **Implicit sites**: a declaration with a written type, `=`, an argument, `return` from an `out` function, and a chain operand. `return` from a function with a plain value result does not convert, since for `Text` that result is a borrow.
- **A value given to a `piece` or `tuple` of another type is now an error at resolution.** `var tag Tag = 5` used to reach the C compiler. I limited the new check to `piece` and `tuple` targets to keep the risk low; `struct` and `object` targets are as before.
- **Left end of a chain**: `count + "!"` is still an error (it is numeric `+` with a text). The plan asked for a left end of `Text` only.
- **Visibility through a path** looks at the whole receiver expression for a module name, so `X.shared.inner.area()` qualifies. Generic code and compiler-generated lookups (no origin scope) see every extension.
- **`using Foo.Bar` shows extensions written in `Foo`**, as the plan asks. The reverse does not hold: `using Foo` does not show what `Foo.Bar` adds.
- `using` needs the full module path from the file's module (`using ImplVisibility.Tools`), which is existing behaviour, not part of this change.

## Text phase 7: library, element-borrow check, documentation

Done: `TextBuilder`, `TextView`, the `Text` library functions, the element-borrow check, and the documentation page `Ez.Design/Documentation/Text.md`. Tests: `Pass/Text/TextLibrary.z`, `Pass/Collections/ElementBorrow.z`, and Fail tests `ElementBorrowGrowth`, `ElementBorrowLoop`, `TextLendCReturnsPointer`. Every example on the documentation page was compiled and run once as a scratch program.

Library choices to review (the plan named the functions, not their shapes):

- **`find` returns an `Int` index, or -1.** `findFrom(part, start)` is the second form, since ordinary functions are not overloaded by count the way constructors are. `contains`, `startsWith`, `endsWith` return `Bool`.
- **`toUpper` / `toLower` are ASCII only** and return a new text.
- **`toInt()` returns `Int` and `toNum()` returns `Num64`; both `fail`** when the whole text is not a number (no spaces allowed) or the integer does not fit. They are written in Ez, not on `strtol`/`strtod`, because those are commented out in `C/Lib.z` and need a `Char**`. `toNum` is exact for short decimals and can be off by a unit in the last place for long ones.
- **`TextView` is a `struct`** (pointer and count, not NUL-terminated), from `text.view(start, count)` and `builder.view(start, count)`. Nothing checks that its source is unchanged while it is used. It does not convert to a C string or to a `Text`; `toText()` copies it.
- **`slice(start, count)`** is the owning partner of `view`: a new text.
- **`TextBuilder`**: `append(Text)`, `appendView(TextView)`, `add(Char)`, `insert`, `remove`, `set`, `at`, `clear`, `reserve`, `view`, `toText()` (copies) and `take()` (hands the buffer to a new `Text`, no copy, builder left empty). The plan spoke of `Text(builder)` taking the buffer over. A constructor parameter is a read-only borrow, so it cannot empty the builder; `take()` on the builder does it instead.
- The builder has no `+=` and is not a `+` operand. It starts with no buffer and grows by doubling from 16.

The element-borrow check (gotcha 8), as built:

- A local `ref` aimed at `collection[index]` (through an index operator) is tracked with the collection's path (`names`, `me.names`).
- A method "may move the items" when it assigns a pointer field of `me`, or calls a method on `me` that does. This is worked out from the bodies, so `List.add` and `List.reserve` count and `List.clear` or an item's own methods do not. No attribute is needed.
- A use of the `ref` after such a call on the same path, or after the collection is assigned as a whole, is an error until the `ref` is re-aimed. Loop bodies are walked twice.
- **Not caught, and documented as such**: growth inside another function that was passed the collection, a `ref` from `first()` / `last()` or a `for` loop variable, a `ref` held in a field, and a `TextView`. Branches are walked in order rather than merged, so a `ref` re-aimed in only one branch is treated as re-aimed.

Two additions outside the plan's list, both needed to make the page's examples true:

- **A new text can be lent to a `const C.Char*` parameter** (`IO.print("Hello, " + name)`). Phase 5 only lent to a `Text` parameter, so the most common use of `+` was an error. The same rule applies: the temporary is dropped when the call returns, and a call that returns a pointer is refused. A new text in a variadic position (`IO.write("%s", a + b)`) is still an error.
- **A value returned by a function of another module now registers its type in the calling module.** `var key = line.view(0, 4)` produced C with an incomplete `struct EzTextView`, because nothing in the calling module named the type. This was an old gap for any non-generic `struct` returned across modules and held in an inferred `var`.

Still open after phase 7, for the phase 8 review:

- `names.add("a")` with a literal needed `Text("a")` or `copy`. Solved by `@autoCopy` below.
- A new text is still not a receiver (`a.slice(0, 2).isEmpty()`, `Text("42").toInt()`).
- `Bool` to `Text` (see phase 6).

## Text phases 8 and 9: automatic copies (`@autoCopy`)

Asked for on 2026-12-22 after the review of phase 7: passing a literal to an `in` parameter needed an extra `out` local (`Ez.Examples/Person/Greet.z`).

Done: a type attribute `@autoCopy`, set on `Text`. A value of a marked type that keeps its owner is copied where another owner takes it. `Greet.z` now passes `"Bob"` and `"Sue"` directly. Tests: `Pass/Text/TextAutoCopy.z` (counts every copy through the shared buffer), Fail tests `AutoCopyWithoutCopy` and `CopyNotAutomatic`.

How it is built: the copy is inserted during resolution as an ordinary `copy` node (`AutoCopy.cs`), at the same four places as the conversions of phase 6. Ownership analysis and lowering see nothing new.

Judgement calls to review:

- **The name is `@autoCopy`**, to match `@autoInit` and `@toParam`. The plan's tentative name was `@autocopy`.
- **Moves still move.** An `out` local or `in` parameter given to an owner hands its text over, as before, with no increment. Only a value that could not give its owner up is copied. So `init(in name Text) { me.name = name }` costs nothing, and `init(name Text) { me.name = name }` costs one increment.
- **A literal to an `in` parameter is a copy of the literal**, which does nothing at run time: the record is passed as it is, never counted or freed.
- **The attribute needs a declared `copy`** and is accepted on a `piece` or `tuple` only, since only they can declare one. Nothing checks that the `copy` is constant-time; that is the author's promise.
- **This closed a hole in the explicit rule.** Before, `var s = bob.name`, `q.name = p.name`, `var e = names[0]` and `var b = someRef` compiled without `copy` and made a second record without running `copy`, so a `Text` buffer was released twice. Only a plain `var` or parameter name was refused. With `@autoCopy` all of these copy correctly for `Text`.
- **The same hole for a `piece` or `tuple` that is not marked is closed too** (confirmed on 2026-12-22 with a piece that owns a buffer: `var b = thing.buffer` compiled and crashed on the second free). Reading one out of a field, an item, a `ref`, a loop variable or a global into an owner is now an error that asks for `copy` or `ref`. No test, example or Rain file relied on the old behaviour. Fail tests: `CopyFieldNotAutomatic`, `CopyItemNotAutomatic`, `CopyRefNotAutomatic`. Not covered: an `object` read from a field into a `var`, which has its own rules and was not looked at.
- I removed the now redundant `copy` from the examples I had migrated in phase 4 (`ECS.z`, `Animals.z`, `Greet.z`), from `Problem` in the library, and from the documentation examples. An explicit `copy` of a text is still valid and means the same.
- A new text in a variadic position (`IO.write("%s", a + b)`) and a new text as a receiver are unchanged, still errors.
