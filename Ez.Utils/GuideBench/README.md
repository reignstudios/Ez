# GuideBench

A measure of what `ez guide` saves an agent. **Not run yet** (`TODO.md`): it costs agent sessions, so it is started by hand and never by `ez suite`. The reasoning is in `PLAN_GUIDE.md`, section 5.

## The question

Does an agent that starts from `ez guide` reach the right rule in fewer turns and with less read, and is its answer as good or better?

## Arms

| Arm | `AGENTS.md` the session starts with |
|---|---|
| Before | The repository's `AGENTS.md` without the `ez:begin` block, and `ez guide` not mentioned |
| Guide | The repository's `AGENTS.md` as it is |

Everything else is the same: the same checkout, the same model, a fresh session for every task, no memory.

## What is recorded for each session

From the session log:

- model turns, and tool calls by kind (search, read, shell)
- files read and bytes read
- input and output tokens
- seconds from the first to the last turn
- every `ez guide` call and whether it printed `Invalid Term`
- the answer, graded against the key in `Tasks.md`: right or wrong, and whether the section the answer cites is the one of the key

## Runs

1. **First pass:** the rule questions of `Tasks.md`, both arms, three sessions each, one model. With 20 questions that is 120 short sessions.
2. Read every `Invalid Term` of the Guide arm. Each is a word an agent expected: add it as `Also` to the term it meant, or as a new term. Run the Guide arm again.
3. **Full pass**, only if the first shows a gain worth knowing more about: add the program and compiler tasks, and a smaller model, which has the most to gain.

## Without an agent

Two numbers need no session and can be taken at any time:

- **Read saved by sections.** For each `Spec` reference of each term: the size of the file against the size of the section `ez guide` names. (`Types.md` is 48 KB and its `struct` section is under 1 KB.)
- **Coverage.** Of all words in backticks in `Ez.Design/Specification` and `Ez.Design/Documentation`, how many are a term or an `Also`. The frequent ones that are not are the terms to add.

Neither is scripted yet.
