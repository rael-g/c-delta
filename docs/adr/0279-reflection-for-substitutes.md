# 279. Reflection for substitutes

Date: 2026-12-06

## Status

Accepted

Amends [187. Scope of M6 to M10](0187-scope-of-m6-to-m10.md)

Amends [189. Tests and assertions](0189-tests-and-assertions.md)

## Context

Not recorded.

## Decision

What the substitutes need comes into M9 with them. A hook writes a substitute from the methods of an
interface, the interfaces it extends and the signature of each function pointer of a table, so
reflection describes them: `Methods` and the new `Interfaces` of an interface, `GenericMethods` so a
hook can refuse what it cannot write, and `Invoke()` of a delegate or function pointer.
`GenericMethods` is a list of its own so that code walking `Methods` to bind delegates never meets a
method it cannot bind. `[Test(Panics = ...)]` and references with `Test="true"` move from the arc
Testing to M9, since a package of substitutes is a test reference and the tests of the std check
their panics.

## Consequences

Not recorded.
