# 20. Uses of interfaces

Date: 2026-11-24

## Status

Accepted

Amended by [188. Construction of interface values](0188-construction-of-interface-values.md)

## Context

Not recorded.

## Decision

Interfaces have three uses: constraint (static dispatch), `Dyn<I>.Of(ref x)` (fat pointer), and
`[Union]` (tagged union by value). The implicit struct to interface conversion exists only for
`[Union]`, where its C# meaning (a copy) is kept without the heap.

## Consequences

Not recorded.
