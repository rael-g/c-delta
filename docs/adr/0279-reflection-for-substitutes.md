# 279. Reflection for substitutes

Date: 2026-12-06

## Status

Accepted

Amends [189. Tests and assertions](0189-tests-and-assertions.md)

## Context

Not recorded.

## Decision

A hook writes a substitute from the methods of an interface, the interfaces it extends and the
signature of each function pointer of a table, so reflection describes them: `Methods` and the new
`Interfaces` of an interface, `GenericMethods` so a hook can refuse what it cannot write, and
`Invoke()` of a delegate or function pointer. `GenericMethods` is a list of its own so that code
walking `Methods` to bind delegates never meets a method it cannot bind.

## Consequences

Not recorded.
