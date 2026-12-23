# 137. Stack memory

Date: 2026-11-25

## Status

Accepted

## Context

Not recorded.

## Decision

Stack memory of constant size outside loops is a function-wide array local; otherwise an `alloca`
rvalue. Each `stackalloc` evaluation gets new memory, as in C# (D156); a collection expression
reuses one storage, as Roslyn's inline array does. `alloca` names its initialization so Debug can
fill it.

## Consequences

Not recorded.
