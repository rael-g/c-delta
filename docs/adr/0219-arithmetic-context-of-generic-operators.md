# 219. Arithmetic context of generic operators

Date: 2026-12-04

## Status

Accepted

## Context

C# has two operator names for three CΔ contexts, so a generic `unchecked(a + b)` called the
primitive's default operator and panicked on `int`.

## Decision

The arithmetic context of an operator on a type parameter is the context where it is written. The
context belongs to the expression, and instantiation replaces a primitive's operator by the
operation itself anyway, so the constrained call carries the mode and the primitive's operation
takes it; a struct's operators keep deciding for themselves, as C# lets them.

## Consequences

Not recorded.
