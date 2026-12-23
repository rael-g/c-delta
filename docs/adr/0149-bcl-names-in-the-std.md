# 149. BCL names in the std

Date: 2026-11-25

## Status

Accepted

## Context

Not recorded.

## Decision

Std types take the BCL's names when they keep its meaning. `Dictionary`, `HashSet`, `Queue`,
`Stack`, `StringBuilder`, `Random`, `Stopwatch` are structs over explicit allocators, but a C#
programmer finds them where expected (D002).

## Consequences

Not recorded.
