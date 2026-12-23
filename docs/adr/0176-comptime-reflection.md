# 176. Comptime reflection

Date: 2026-11-26

## Status

Accepted

## Context

Not recorded.

## Decision

Comptime reflection walks fields and methods. A loop over a comptime-only value is unrolled, the
folding of conditions extended to loops, so code that runs at run time walks a type field by field
with each description a constant. Methods bind to delegates through `As<TDelegate>()`, whose type is
a type argument, so C# type checking holds; the compiler checks that the signatures agree, and a
`void*` parameter adapted by a thunk lets a table dispatch over methods whose types it does not
know. Finding behaviours by name or attribute is comptime's, not a generator's.

## Consequences

Not recorded.
