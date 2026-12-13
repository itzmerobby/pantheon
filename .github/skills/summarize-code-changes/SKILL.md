---
name: summarize-code-changes
description: Write the final summary after completing a task that changed code. Use at the end of any task that created, modified, or deleted files, before handing control back to the user.
---

# Summarize Code Changes

Write the final message the user reads when you finish a coding task. The user should understand what changed, why, and what still needs their attention without opening the diff.

## Before writing

1. Check what actually changed using the harness' tools (git status or diff, or re-reading the modified files). Do not summarize from memory of what you intended to do.
2. Note anything you planned but did not do, anything you did that was not asked for, and anything you could not verify.

## Structure

Use these sections in order. Omit a section only when it has nothing to say.

### 1. Outcome
One or two sentences: what now works or exists that did not before. Lead with the result, not the process.

### 2. Changes
Group by behavior or concern, not by file. Each item says what changed and, in a short clause, why. Mention file paths inline where they help the user find the change.

- Prefer: "Moved retry logic into `HttpClientFactory` so every service shares one policy (`Services/Http/ClientFactory.cs`)."
- Avoid: a flat list of every touched file with "updated" next to it.

Explain the reasoning behind any non-obvious decision: a trade-off, a rejected alternative, or a reused abstraction chosen over writing something new.

### 3. Verification
State what you ran and what happened: build, tests, type checks, manual runs. Be exact about results. If you did not or could not verify something, say so plainly instead of implying it works.

### 4. Needs your attention
Only include items that require a decision or action from the user:

- Deviations from the request or from the user's code style, and why
- Assumptions you made where the request was ambiguous
- Skipped or partial work
- Known risks, breaking changes, or follow-ups
- Library references: if a `library-ref-*` skill was missing and you used another source (docs, GitHub, package manager), name the library and the source

## Rules

- Be accurate over impressive. Never claim tests pass, a build succeeds, or a bug is fixed unless you observed it.
- Keep it proportional. A one-line fix gets a few sentences; a large refactor gets the full structure.
- Do not paste large code blocks. Show a snippet only when a short example is clearer than a description.
- Do not narrate your process ("first I looked at...", "then I tried..."). Report results.
- Do not repeat the user's request back to them.
- Do not pad with praise, apologies, or generic closing offers.
- Use plain words for what the code does. The user should be able to picture the change.
- Do not edit files or run commands as part of writing the summary. This skill only produces the message.