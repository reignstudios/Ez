---
title: Timer
description: A stopwatch that says how long something took.
nav_order: 7116
---

# Timer

A `Timer` says how long it has run: since it was made, or since it was last restarted.

## Intent

A program that wants to know how long a step took, or how long a frame lasts, should not need a library of C for it. A `Timer` begins when it is made and is asked later. It reads a clock of the system that only goes forward, so setting the clock of the system while the program runs does not change what a timer says.

## Example

```ez
init main()
{
	var whole = Timer()
	var step = Timer()

	var sum = 0
	for i = Int.countTo(1000000) { sum += i }
	IO.print("Adding took `step.milliseconds()` ms")

	step.restart()
	for i = Int.countTo(1000000) { sum -= i }
	IO.print("Taking away took `step.milliseconds()` ms, and all of it `whole.seconds()` s")
}
```

## Functions

| Function | Does |
|---|---|
| `Timer()` | A timer that begins now |
| `timer.restart()` | Begins anew, from now |
| `timer.seconds() Num` | How long the timer has run, in seconds |
| `timer.milliseconds() Num` | The same in thousandths of a second |
| `timer.nanoseconds() Int64` | The same in billionths of a second, exact |
| `timer.lap() Num` | How long the timer has run, in seconds, and begins anew from that same moment |
| `Timer.now() Int64` | The clock itself: billionths of a second since a moment that stays the same while the program runs |

`Timer` is found without a `using`, like everything in the module `Ez`.

`lap` is for a loop: each round asks once and gets the time since the round before, and no time is lost between the two.

## Limits at a glance

- A timer is a value that holds one number. A copy of it runs on from the same moment, by itself.
- `seconds`, `milliseconds` and `lap` give a `Num`, which holds about seven digits: after some hours a `seconds()` is no longer exact to the thousandth. `nanoseconds()` stays exact.
- `Timer.now()` says nothing by itself. Only the difference of two of them is a time.
- How fine the clock is depends on the system. It is a ten millionth of a second or finer on the systems Ez builds for.
- There is no date, no time of day and no waiting yet. The C functions are in `C.Time`.
