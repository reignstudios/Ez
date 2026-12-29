# GuideBench

A measure of what `ez guide` saves an agent. It costs agent sessions, so it is started by hand and never by `ez suite`. The first pass ran on 2026-12-28; its result is at the end of this file. The reasoning is in `PLAN_GUIDE.md`, section 5.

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

## How a pass is run and measured

Each session is a subagent with the task as its whole prompt: the folder of the repository, "start by reading AGENTS.md and follow it", the question, and "answer in two sentences, then `Section: File.md#heading`". The Before arm works in an export of the commit before `ez guide` and is told not to run `ez`. `Measure.py FOLDER` reads the transcripts (`.jsonl`) of the sessions and prints the numbers; `-csv FILE` writes one row for each session.

## First pass, 2026-12-28

20 rule questions, three sessions for each arm, Claude Sonnet. Three arms: Before, Guide (the block without `-text`), and Text (the block that tells the agent to run `ez guide <term> -text`, added after the first two arms were read). Rows are in `Results-2026-12-28.csv` and `Results-2026-12-28-text.csv`.

| Arm | Sessions | Turns | Tool calls | Text read (chars) | Seconds | Ran `ez guide` | Cited the right section |
|---|---|---|---|---|---|---|---|
| Before | 60 | 3.00 | 2.62 | 11,480 | 5.1 | 0 | 47 (78%) |
| Guide | 60 | 3.15 | 2.62 | 8,545 | 5.2 | 20 | 51 (85%) |
| Text | 60 | 2.88 | 2.32 | 9,362 | 4.8 | 9 | 43 (72%) |

The sessions of the Guide and Text arms, split by whether they ran `ez guide`:

| | Sessions | Turns | Seconds | Cited the right section |
|---|---|---|---|---|
| Did not run it | 91 | 2.92 | 4.7 | 65 (71%) |
| Ran it | 29 | 3.31 | 5.9 | 29 (100%) |

What it shows:

- **No saving in turns or time on these questions.** A question about one rule takes about three turns either way: one search, one read, the answer. `ez guide` replaces the search and cannot remove it. The differences between the arms are inside the noise of three sessions.
- **Most sessions did not use it.** With `AGENTS.md` saying to run `ez guide` first, the agent ran it in 20 of 60 sessions, and in 9 of 60 once the block named `-text`. The others went straight to a search of the specification, which the model has as a built-in tool.
- **Where it was used, the reference was right every time** (29 of 29). Without it, about one answer in four named a section that is not the one, often a heading that does not exist (`Bindings.md#temporaries`, `Errors.md#which-bodies-may-fail`, `Bindings.md#L79`). The gain measured here is exactness of the reference, not speed.
- **Tokens are not moved by it.** Every turn of a session carries about 68,000 tokens of fixed context, so 190,000 to 215,000 for a session, against a few thousand characters of specification read.
- **Words that found no term:** `-reparse`, `temporary`, `suite`, `unreached file` and `!` (asked for `!Life` in an `all` loop). The first four now find one. `!` alone does not: it is also the mark of a weak type, and `leave out` finds the `all` loop.

What it does not show: the answers themselves were not graded one by one, only the section each cites. The questions are easy: one rule, in a specification small enough to search in one step. One model, three sessions each. The Before arm had the `ez guide` block in its context like every session of this repository, and was told not to run `ez`. Nothing here measures a program being written, or an error with a `GUIDE:` line being fixed, which is where a pointer to the broken rule should matter most.

What follows from it: the open question is use, not the tool. To try next: the program and fix tasks of `Tasks.md`; a larger specification or a smaller model; and wording or placement of the block that makes an agent reach for `ez guide` before its own search.

## To try in a later pass

- **Ask the agent to count its `ez guide` calls** (Philip, 2026-12-28, a cautious theory). A line in the task or in the `AGENTS.md` block such as "end your report with the number of times you ran `ez guide`" may make an agent reach for the command, and the count is useful to have in any case. **Why it may be a net loss:** it is extra work in every session, also the ones where a search was the right tool; an agent may run the command only to have a number to report, which adds a turn and helps nothing; and a count the agent reports itself can be wrong, so `Measure.py` should still count from the transcript. Try it as its own arm against the Guide arm, and keep it out of the standard block unless it wins on turns as well as on use.
- **A larger model** as a fourth point: Philip's reading of the first pass is that exact references save the hunt that follows a wrong one, which one-rule questions on a small model do not show. The program and fix tasks are where that would appear.