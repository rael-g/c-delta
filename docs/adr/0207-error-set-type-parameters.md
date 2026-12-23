# 207. Error-set type parameters

Date: 2026-12-04

## Status

Accepted

## Context

The corelib's `Fail<E>` already needs the constraint and generic helpers over errors, such as
`Assert.Error<T, E>`, are ordinary C#, while instantiating such functions in the frontend would give
generics two paths through the pipeline.

## Decision

A type parameter constrained to `struct, Enum` is an error set, which the IR carries until
instantiation. `errorset(param E)` follows `param T`: it exists only in `Lowered` and becomes the
set of its argument's member names.

## Consequences

Not recorded.
