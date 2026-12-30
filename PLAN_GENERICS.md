# Generics: what a function of a generic type destroys

**Built 2026-12-30, steps 0 to 6**; each step below says what was done, and section 3 has the times before and after. What follows is the plan as it was written. Written 2026-12-29 after `Rain.Input` ran into it; Philip asked for the plan before any work, so that the cost is known first.

**Decided (Philip, 2026-12-29):** this is needed, and the `all` loop check already does it in its own way, so the goal is to **unify**: one way to say what a type owns once its parameters are known, used by both. The step that makes one walker (step 6) is part of the work and not optional. Not scheduled yet: other small issues come first.

## 1. The problem

A checked weak reference needs its check again only after something it may point at was destroyed (`Bindings.md`, "What a `free` ends"). The compiler knows which types a statement can destroy, with one large hole: **a drop of a value whose type is a type parameter counts as destroying anything.**

```ez
ref camera Camera3D!
var names List<Text>

func frame()
{
	if !camera { return }
	names.clear()               # Drops `Item` inside `List<Item>`: "anything" was destroyed.
	camera.moveTo(...)          # ERROR: Check this `weak` reference against `nil`.
}
```

A `Text` is not a camera, so nothing here can end `camera`. The compiler cannot see that, because it looks at `List<Item>.clear()` once, with `Item` unknown, and keeps one answer for every `List<...>`.

The effect goes up through every caller. A function that calls a function that clears any list destroys "anything" too, and so does everything that calls it.

### Where it is today

- `TakeAction.addDestroyedType`: `if (generic.valueType == null) flow.destroysAny = true; // A type parameter may be anything.`
- The same function, for a `union`: `flow.destroysAny = true`. A `union` that is a C type (`SDL.Event`) owns nothing, and still counts as anything.
- `FunctionFlow` holds the effects of one function (`destroysAny`, `destroys`, `destroyCalls`, `writes`, `unknownWrites`). There is one per `FuncDefine`, so one for `List<Item>.clear` and not one per `List<Text>`, `List<Ship>` and so on.
- `finishFunctionFlow` carries effects from callee to caller until nothing changes. `flow.calls` is keyed by the called function only. It does not know the type of the receiver at each call.

### What it costs in Rain today

Nothing is checked twice in the examples right now, because the library was written around the hole:

- **The binds of `Rain.Input` are a chain of weak references** (`firstKeyBind`, `me.next`, `me.before` in `Input-Binds.z`), where Philip asked for a `Some<KeyBind!>`. A `Some` that is pruned each frame made `Events.update()` destroy "anything", and every example then had to check `camera` again after it. A `KeyBind!` is weak, so removing one destroys nothing at all.
- **`Rain.Events` could not keep a `List<SDL.Event>` and clear it** each frame, for the same reason (the list is gone now for another reason, but the limit stays for the next library that wants one).
- The rule a library author has to know today is "do not clear, remove from or replace an item of a collection in anything a frame calls". That is not a rule anyone would guess.

The line this saves in a program is small (`if !camera { return }`). What it really removes is the reason library code is bent out of shape.

## 2. The change

**A function of a generic type records "destroys my type parameter" in place of "destroys anything", and each call fills in the real type from the receiver.**

1. `FunctionFlow` gets a set of type parameters it destroys (`destroysParams`). `addDestroyedType` adds the parameter there where it sets `destroysAny` today.
2. `flow.calls` also keeps, for each called function of a generic type, the receiver types it was called with (`List<Text>`, `Some<KeyBind!>`, or `List<Item>` when the caller is generic itself).
3. When effects go from callee to caller, each destroyed parameter is replaced by the argument of the receiver and walked with `addDestroyed`, which already knows what a type owns through its fields and arguments. An argument that is weak destroys nothing. An argument that is the caller's own parameter stays a parameter of the caller.
4. `analyzeCallEffect` does the same replacement at the call it is looking at, before it asks `mayPointAt`.
5. A call with no receiver to read (an operator, an implied call) keeps today's answer: anything.

**Found in step 0, and not covered above: most drops of a collection are not a call with a receiver.** A local `List<Text>` that ends, or a field of that type in an object that is freed, runs `List<Item>._free` through `destroyCalls`, with no `Call` node at all (81 such in Asteroids). With point 5 as written those keep "anything", and the change would only help `clear()` and `remove()`. They need no receiver: `addDestroyed` reaches that `_free` while it walks a type name that has its arguments (`List<Text>`), and it walks the arguments in the same step. So a destroyed parameter of a function in `destroyCalls` is already covered, as long as the function was added for a type whose arguments were walked. A constructor (`List<Text>()`, 375 calls) has its arguments in the type name it is called by, and can be read like a receiver.

`AllLoopAnalysis.itemHostsOf` already does step 3 for a drop inside an `all` loop, on its own, with its own walker (`addOwned`). That is the proof it works, and a reason to end with one walker (section 5).

### The `union`

A `union` should destroy what its alternatives own, and a C `union` nothing. This is a separate, small change in `addDestroyedType`. `List<SDL.Event>.clear()` needs both changes; `Some<KeyBind!>` only the first.

### What stays "anything"

- A type parameter of a function, as opposed to one of its type (`func swap<T>(...)`). It can be done the same way from the arguments of the call. Left for later: the collections are the case that hurts.
- An owned value of a trait type. It could be narrowed to the types that implement the trait, as a `free` through a trait already is.
- A consuming `take`, and a function the compiler cannot see into.
- A type nested deeper than 16 levels (the guard that is there today).

### The other way, not chosen

Keep one `FunctionFlow` per specialization (`List<Text>.clear`, `List<Ship>.clear`). It is exact with no replacement step, but the number of flows grows with every type a collection is used with, and the whole analysis runs over each. The change above adds work only at calls of generic functions.

## 3. Compile time (a guess, to be measured first)

Not measured: what share of a build this analysis is. Measured: `ez check Game` in `Examples/Astroids` takes 0.51 s in all, three runs, so the whole of it has little room to hide a large cost.

What I expect, and why:

- **Functions that are not generic are untouched.** They have no parameters to record or replace.
- The added work is one walk of a type per distinct pair of (generic function, receiver type), each time the callee's set grows. The walk stops at depth 16 and can be remembered per type.
- The loop that carries effects upward runs until nothing changes. Sets of parameters make it run a little longer than a single flag does, since a set can grow more than once. The number of type parameters in a program is small.
- `finishFunctionFlow` has a second loop that walks every function body again until the guarantees settle. The receiver types are recorded during that walk, which is already paid for.

Where it could go wrong: a generic type that calls itself with a growing argument (`List<List<...>>`) would never settle without the depth guard, and a program with very many distinct collection types makes many pairs.

### Measured (step 0, 2026-12-30)

`ez check Game -flowStats` in `Ez.Projects/Asteroids` (the example `Examples/Astroids` is gone; the game took its place and is larger). Five runs, all within 4 ms of each other:

| | |
|---|---|
| The whole of `ez check Game` | 0.68 s |
| "Resolve statements", the pass the analysis is part of | 0.43 s |
| `finishFunctionFlow` in all | 0.138 s, a fifth of the check |
| of that, walking every function body (3 walks) | 0.108 s |
| of that, carrying effects from callee to caller (5 rounds) | 0.006 s |
| Functions with a body | 3293, of which 377 belong to a generic type |
| Functions that destroy "anything" today | 126 |
| Functions of generic types that are called | 141, on 38 receiver types, in 139 pairs |
| Calls of one with no receiver | 375 of a constructor (`List<Text>()`), 273 implied (81 of a `_free`, 76 of an `init`, 116 of an operator) |

`ez suite`: 797 tests in 29 s, twice.

What it says about the guess: the loop this plan makes heavier (carrying effects) is 6 ms, under 1% of the check, and 139 pairs is the number of type walks it adds before any are remembered. The walks of the bodies are where the time is, and they gain one lookup per call of a generic function. Nothing here points at a cost near the 50% that would mean a rethink.

After all six steps (2026-12-30, same machine, five runs): `ez check Game` 0.66 to 0.69 s, `finishFunctionFlow` 0.118 s (0.089 s in the walks, 0.006 s carrying effects), 3 functions destroy "anything" where 126 did. `ez suite`: 805 tests in 29 s. The analysis is a little faster than before, because far fewer functions carry "anything" up to their callers.

**Step 0 measures; it is not a gate** (Philip, 2026-12-29). Time the analysis alone before and after, on Astroids and on the full `ez suite`, and write the numbers here. A small rise during the work is expected and is no reason to stop. Only something massive, 50% or more on `ez check` of Astroids, is a sign: not that this change is wrong, but that something in how generics are handled could be designed better, and that is then looked at before going on.

## 4. Steps

Each is its own commit, and each leaves the suite passing.

0. **Measure.** A timer around `finishFunctionFlow` (kept behind a driver option if it is useful later). Count the generic functions called and the distinct receiver types in Astroids. Small.
1. **The `union`.** Done 2026-12-30: a `union` destroys nothing, whether of C or not, since it never destructs and cannot hold an owner (`Types.md`). `Pass/Lifetime/FreeNarrowUnion`.
2. **Record parameters.** Done 2026-12-30. In Asteroids all 126 functions that destroy "anything" do so through a type parameter, so each can become exact. A destructor is given the type of the value it runs for (`analyzeCallEffect(..., receiver)`), and a constructor is read by the type it names. The 388 calls that still have no type to read are all of the math types through an alias (`Vec3` is `V3D<Num32>`) and their operators, which destroy nothing. As planned: `destroysParams` in `FunctionFlow`, receiver types in `flow.calls`, and nothing reads them yet: where they would be read, the answer is still "anything". No behaviour changes, so the suite proves nothing broke. Medium.
3. **Replace at the call.** Done 2026-12-30 (`fillInParams` in `finishFunctionFlow`, `filledIn` in `analyzeCallEffect`). In Asteroids 3 functions destroy "anything" where 126 did, and the analysis takes 0.12 s where it took 0.138 s: fewer functions carry the flag upward. `Pass/Lifetime/FreeNarrowGeneric`, and `Fail/FreeGenericSame`, `Field`, `Base`, `Nested`, `Local` and `Trait`. A type named without its arguments (an alias) and a generic base still count as anything. As planned, tests both ways:
	- Passes: `List<Text>.clear()`, `Some<Bind!>` pruned, a generic type that holds a `List<Slot<Item>>`, a function three calls away from the clear.
	- Still an error: `List<Camera3D>.clear()` with a checked `camera`; a list of a type that owns a camera through a field; a list of a type that `camera`'s type derives from; a list of a trait type.
	Medium to large. Most of the half day is here.
4. **Specification.** Done 2026-12-30. "What a `free` ends" is a section of `Bindings.md` now, so `ez guide weak -text` and `ez guide free -text` print it (neither did), and the error that asks for the check names `ez guide weak`. As planned: `Bindings.md`, "What a `free` ends": the line "where the compiler cannot tell (an owned value of a type parameter ...)" changes. Run `ez guide weak -text` and `ez guide free -text` and fix what they print.
5. **Give Rain back what it bent.** Done 2026-12-30: `keyBinds`, `mouseBinds` and `stickBinds` are a `Some` of weak references, a bind adds itself in its `init`, and `beginBinds` takes out the ones that read as `nil`. The three are built when the first bind is (`makeBinds`), since a global cannot take a constructor as its value yet. `Examples/Binds` prints what it printed, and ends with a weak reference that stays checked across a frame. As planned: The binds as `Some<KeyBind!>` (and the same for mouse and stick binds), without the chain. `Examples/Binds` checks them. Small.
6. **One walker.** Done 2026-12-30: `OwnedWalk` (`Syntax/Actions/OwnedWalk.cs`) walks a type name with its arguments, its fields and its bases. `TakeAction.DestroyWalk` and `AllLoopAnalysis.HostWalk` say what each keeps of what it finds, and both read the receiver of a call with `OwnedWalk.receiverOf` and its argument for a parameter with `argumentOf`. Left apart: the `all` loop check asks whether a function drops any item (`dropsItems`) and then takes every argument of the receiver, where the weak check knows which parameters; it runs before the flows exist, so sharing that needs the two passes in another order. As planned: `AllLoopAnalysis.addOwned` and `TakeAction.addDestroyed` answer the same question, and `itemHostsOf` reads the receiver the way step 3 does. One of each, used by both analyses. Small to medium. Part of the goal. (2026-12-30: `RowMoveAnalysis`, the check of `Free = true`, is a third user of `ownedHosts` and `addOwnedFields`; it is part of the same class and follows along.)

Steps 0 to 4 are the half day; 5 and 6 come on top. Step 0 and 1 are safe to do on their own at any time.

## 5. What else it gives, or brings together

- **One answer to "what does this type own, once its parameters are known".** Two analyses ask it today with separate code (the `all` loop drop check and the weak check). TODO has a third that needs it: skipping the destructors of a `piece` or `tuple` with nothing to destroy "needs a per-type fact ... decided per specialization for generic types".
- **The call records its receiver type.** TODO lists "per-specialization effects for generic functions" under tuning. Whatever effect is tracked per call (what a function writes, what it mutates), it needs the same record this plan adds.
- **Collections stop being special for a library author.** Clearing a list of numbers in a frame has no effect on anyone's weak references, as one would expect.

Near it, but not solved by it:

- A checked field path (`me.target`) still loses its check at any `free`.
- `AllLoopAnalysis.freedTypes` does not narrow an owner by the loop's aspects.
- A borrowed value of a parameter's type assigned to an owner is not checked (TODO, found with `Strict`). It is also "generic code is looked at once", but the fix is a check per specialization and not an effect at a call.

## 6. Open questions

- Should a trait binding be narrowed to its implementers in the same work, or wait?
- Does the specification say "the arguments of the receiver" in those words, or only that the compiler knows more than before?
