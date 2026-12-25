# 361. A failed callback zeroes its outputs

Date: 2026-12-26

## Status

Accepted

Amends [267. Annotation vocabulary](0267-annotation-vocabulary.md)

## Context

A callback can hand results back to C through `ann.out` parameters. When the delegate or the
implementation of a callback fails, by an exception in C# or an error `Result` where the callback
has a status, the trampoline returned the failure and left the outputs as C passed them, while an
implemented slot that fails writes the zero value to its outputs (D353). C that reads an output
after a failure then read what it had there before.

## Decision

- When a callback fails, its trampoline writes the zero value to each `ann.out` pointer C passed,
  before it returns the failure, in every language, as the trampoline of an implemented slot does.

## Consequences

A callback and a slot end a failure the same way, and C never reads an output the callback did
not write. The outputs are written twice when the delegate had already written them before it
failed.
