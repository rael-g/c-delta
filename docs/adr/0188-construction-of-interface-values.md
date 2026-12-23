# 188. Construction of interface values

Date: 2026-11-27

## Status

Accepted

Amends [20. Uses of interfaces](0020-uses-of-interfaces.md)

## Context

It replaces the `Dyn<I>.Of` of D020, which named a mechanism a C# programmer does not know and reads
like C#'s `dynamic`; the new name says what is made, a value of the interface, from `x`.

## Decision

An interface value is made with `Interface<I>.Of(ref x)`. Only interfaces are made this way, so the
name never stretches to anything else. The IR keeps its `dyn` type, the compiler's name for the
mechanism.

## Consequences

Not recorded.
