# 15. The Try intrinsic

Date: 2026-11-24

## Status

Accepted

## Context

C# has no expression that can, and `try` is taken. Its name states the control flow. A postfix `?`
would be lighter but is not C# syntax, so Roslyn could not parse it, and `!` keeps its operand's
type; a method name of the corelib is CΔ's own, so no version of C# can give it another meaning.

## Decision

`Try` is an intrinsic extension method that returns from its caller: `r.Try()`. It is postfix, as
`Catch` is, so a chain reads in the order it runs instead of nesting calls inside out, and the
operation comes first with the propagation after it.

## Consequences

Not recorded.
