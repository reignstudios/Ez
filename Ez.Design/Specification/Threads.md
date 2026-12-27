# Threads

A program starts threads through the library module `Ez.Threads`. This file holds what is built. What is left open is in `TODO.md`, "Left from step 5".

**Not built yet:** a `@shared` variable that holds more than plain data, where a value would be sent as it passes into or out of a `lock`.

## State for each thread

- A program that has `Ez.Threads` in it keeps the runtime's state for each thread: the fixed allocator's pages, each heap type's lists of freed and of lost instances, the open `free` scopes, and the raised errors. A program without the module keeps one of each, as before, and pays nothing.
- An `object` made on one thread may be freed on another. Its storage joins the freed list of the thread that frees it.
- The flexible allocator (`RAM.allocFlex`) is C's `malloc`, which is safe from any thread. A block may be freed by another thread than the one that allocated it.
- The storage of `entity` and `aspect` types belongs to the main thread. A task does not create, free or loop over entities.
- When a thread ends, the pages of its fixed allocator stay mapped, since instances in them may live on. What it had freed is not handed to another thread yet.

## `Task`

```ez
trait Task Object { func me.run() }
```

- A task is an `object` that a thread runs: its fields are the thread's inputs, its working state and its results. `Task` is a trait of `Object`, so no other category implements it.
- `run` cannot `fail` or `fault` out, as no trait function can.

## `Thread<T Task>`

- `Thread<T>(task)` takes the task (`in`) and starts a thread that calls its `run`. It is a `fatal` error when the system gives no thread.
- `await()` returns once the thread has ended, and lends the task (`ref T`). It may be called any number of times.
- The task is a hidden field: nothing outside `Ez.Threads` reaches it while the thread runs, and `await()` is the only way to it.
- A `Thread` that is freed waits for its thread to end first. A thread is never left running behind its owner.
- `Threads.cores()` is the number of threads the machine runs at once.

## `Tasks<T Task>`

- `Tasks<T>()` holds tasks of one kind. `add(task)` takes the task (`in`) and queues it for the program's worker threads; it starts as soon as a worker is free.
- **The workers are shared.** There is one set for the program, one thread for each core but the main one and at least one, started when the first task is added to any `Tasks`. `Threads.workers()` is their number. Tasks start in the order they were added, over all `Tasks` together.
- `await()` returns once every task that was added has run. **The thread that waits also works**: it runs the tasks of this `Tasks` that no worker has started yet, one after another, so a machine with four cores runs four tasks at once. It runs no task of another `Tasks`. The same holds wherever a `Tasks` is waited for (`each()`, `count()`, `clear()`, and when it is freed). A task may therefore run on the thread that added it, and still has the limits of a task ("What a thread can reach").
- `each()` waits in the same way, then lends each task (`ref T`) in the order they were added. `count()` waits, then gives their number. `clear()` waits, then frees them all, and the `Tasks` can be used again.
- No task is reached while one of them may still run: every member that reaches a task waits first.
- A `Tasks` that is freed waits for its tasks first.

## `@shared`

```ez
var count Int @shared = 0
var score Score @shared
```

- `@shared` marks a module-level `var` as shared between threads. It is an error on a local, a field, a `def` and a variable of C.
- The compiler keeps a lock beside the variable. The lock is a constant in the program's data: it exists before the entry point runs and needs no setup.
- **The name is used only inside a `lock` of it**, on every thread, the main one included, and also where it is only read. Outside one, naming it is an error. Assigning it is a use like any other.
- **It holds plain data for now**: a number, a `Bool`, an `enum`, or a `struct` of those. A `Text`, a collection, an owner, a reference and a pointer are errors until `Sendable` is built.
- In a program without `Ez.Threads` the lock is one byte and locking does nothing.

## `lock`

```ez
lock count { count += 1 }

lock count, score                      # Several at once.
{
	if count > score.best { score.best = count }
}

lock n = Stats.count { n += 1 }        # A short name for the variable inside the block.
```

- `lock` takes one or more `@shared` variables and a block. It waits until no other thread holds any of them, runs the block, and releases them on every way out: the end of the block, `return`, `break`, `continue`, `fail` and `fault`.
- `lock name = variable` declares `name` in the block as a `ref` to the variable. The two forms mix: `lock n = count, score { }`.
- **Several variables are taken in one fixed order**, whatever order they are written in. A variable is named once in a statement.
- `lock` is a word with this meaning only at the start of a statement inside a function, where a name follows it. Elsewhere it is an ordinary name.
- **A borrow of a locked variable does not outlive the block.** It is not assigned to a `ref` declared outside the block, and it is not the `ref` result of a `return` inside it. Passing the variable to a function as a `ref` parameter is how a helper works on it.
- **The block is a `free` scope** ([Ownership.md](Ownership.md)): an `object` freed inside it is destroyed when the block is left, after the locks are released. So a destructor never runs under the lock.

### The three rules

The compiler keeps two facts for each function, solved over the calls: it **may lock** when it has a `lock` or calls a function that may lock, and it **may wait** when it waits for a thread or for tasks (`await()`, `each()`, `count()`, `clear()`, and the freeing of a `Thread` or `Tasks`) or calls a function that may. A call of a trait's function counts as a call of every function that implements it.

1. **Inside a `lock` nothing may lock.** A `lock` written in the block is an error, and so is a call of a function that may lock. The error names the function and where its `lock` is.
2. **So several variables are locked by one statement**, which takes them in a fixed order.
3. **Inside a `lock` nothing may wait.** The thread waited for may need the lock.

A thread therefore holds the locks of at most one statement, taken in one order: two `lock` statements cannot wait for each other. When a helper locks and its caller wants a lock too, the lock moves to the caller, which passes the values down.

Not followed by these facts yet: a function that is run without a call being written (a `fini`, an operator, `_copy`). A `lock` or a wait in one of those is not seen from a `lock` block that runs it.

## What a thread can reach

- **What the `run` of a `Task` can reach touches no module-level `var` that is not `@shared`.** The error names the variable, the task and the calls that lead to it.
- A `def`, and a variable of C (`@C`), are not counted.
- **The storage of entities is the main thread's.** What the `run` of a `Task` can reach has no `all` loop, creates no entity, and frees no entity and no owner of aspects.
- The same limit as above applies: a function that is run without a written call is not followed.

## What may move to another thread

A task moves to its thread with everything it holds, so **the type of a task must be able to move**. The compiler answers this from the type's fields, at the `impl as Task`. Nothing is written on a type to allow it, and nothing is checked when the program runs.

- A type may move when each of its fields may, and so may its base type.
- **These may not**: a `ref` field (a weak reference is one), a raw pointer, an `entity` and an `aspect`.
- A number, a `Bool`, an `enum`, a `Text` and an owner of a type that may move, may.
- A generic type may move when its type arguments may: `List<Int>` does, and a `List` of a `struct` that holds a raw pointer does not.
- **`@sends` on a type** says it may move although it holds a raw pointer; its author answers for it. Its type arguments are still checked. The collections and `Text` are marked so.
- **`@stays` on a type** says it may not move although its fields could (a window, a device of a library with a main-thread rule).
- The error names the field and the reason.

## `send`

Moving an owner to another thread hands over a pointer: an owner has one holder. A `Text` can have several holders in one thread, which share its buffer through a count that is not safe between threads. So **before a value goes to another thread, each `Text` in it takes a buffer that no one else holds**. That is what sending a value means.

```ez
send task               # A statement: makes `task`, and everything it owns, ready to go.

piece List<Item> @sends
{
	var me.items Item[]
	var me.count Count

	send()              # A member, beside `init`, `fini` and `copy`.
	{
		var i Count = 0
		for i < me.count {
			send me.items[i]
			i += 1
		}
	}
}
```

- **`send x`** runs on a value that is owned: a local, a parameter, a field, an item. It changes the value in place and gives nothing back. On a weak reference or a raw pointer it is an error. `send` is a word with this meaning only at the start of a statement in a function, before a name on the same line.
- **What it does is written by the compiler for each `object`, `piece` and `tuple`**: it sends each field the record owns (not a `ref`, a weak reference, a raw pointer or an `@unsafe` field), an owned object through its pointer, then runs the `send()` members, a base type's first. Where nothing in a type needs sending (numbers, a `struct`, an owner of only those), no call is written.
- **`send()` is a member a `piece` or `tuple` may declare once**, with no parameters and no result. It runs on the record as `me`, after its fields were sent. It is for what the compiler does not follow: values behind a raw pointer.
- **A type marked `@sends` that has a `fini` and keeps values of a type parameter behind a raw pointer must declare `send()`.** Without it the values would cross unsent, so it is an error. A collection of the program follows the same rule as those of the library.
- `Text` declares `send()`: a literal, and a buffer with one holder, stay as they are, and a buffer with other holders is left to them while this `Text` copies the bytes into its own. So the cost of a send is one test for each `Text`, and a copy only for the ones that were shared.
- A send is linear in the value, as a copy and a drop are.
- **Where the library sends**: `Thread` and `Tasks` send a task when they take it. A task read after `await()` is not sent: its thread has ended, or no longer holds it.

Not followed yet: an owner held through a trait (`var me.shape Shape`), and a `Chain` or `Stack` is sent link by link through calls, one deep for each link.

## `all ... by`

```ez
all place Place, speed Speed by 64      # Pieces of 64 rows.
{
	place.x += wind.push * speed.step
}

all place Place by * { place.y += 1 }   # The size of a piece is picked when the loop runs.
```

- **An `all` loop without `by` runs on one thread.** With `by`, the rows are handed in pieces to the workers that every `Tasks` shares, and to the thread that runs the loop. The statement ends when every row has been visited.
- `by` takes a number of rows (an integer expression, read once before the loop; less than 1 counts as 1) or `*`. With `*` a piece is the rows of one entity type divided by four times the number of threads, and at least one row.
- `by` is a word with this meaning only after the last parameter of an `all` loop, where no type follows it.
- Each row is visited once. The order of the rows, and which thread runs a row, are not defined.
- The module that holds the loop names `Ez.Threads` (`using Ez.Threads`).

**The body runs on several threads at once**, so these are errors:

- **Assigning what is declared outside the loop**: a local or a parameter of the function around it, and a field of `me`. A body writes to the aspects the loop names. A total is kept in a `@shared` variable, or counted by a loop without `by`.
- **Reading what is declared outside the loop when it is not plain data** (a number, a `Bool`, an `enum`, a `struct` of those). An object, a collection and a `Text` are read into plain locals before the loop. `me` counts as declared outside.
- **`up` with an aspect type the loop also binds** (`all place Place, up parent Place by 64`): a row would read its parent's aspect while another thread writes it. Assigning through an `up` binding is an error in every `by` loop.
- `return`, `fail` and `yield` in the body, a `fail` or `fault` of a call that the body does not handle, and a `break` that would end the loop. `continue` skips a row.
- An `all` loop in the body, creating an entity, and freeing one, written in the body or in what it calls.
- **A global that is not `@shared`, when the body can change it.** The body, and what it calls, reads a global of plain data that nothing the body can reach changes: while the loop runs, the only other code running is a task, which reaches no such global. A global is changed by an assignment, by `take` and `free`, by a call that changes the argument or the receiver it is given, by a `ref` or a pointer aimed at it, and by any function without a body that is given it through a `ref` or a pointer. A `@shared` variable is used inside a `lock`, as everywhere.
- A call that may wait for a thread or for tasks.
- The loop written inside a `lock`: it waits for the workers, and its body may need the lock.

Not supported yet: a `by` loop in an iterator, in a function of a generic type, and inside another `by` loop.

Not checked: a function of C that changes a global of the program without being given it, and a function the body calls with a `ref` to a local declared outside the loop, or to the aspect of an `up` binding, may write through it.
