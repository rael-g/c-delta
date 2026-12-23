# 338. Projections arc beside M10

Date: 2026-12-23

## Status

Accepted

Amends [187. Scope of M6 to M10](0187-scope-of-m6-to-m10.md)

Amends [193. Review in M11](0193-review-in-m11.md)

## Context

The C# and Zig projections waited for the end of M10, but the engine's C# and Zig code needs them
now, and kabic stays in use until they exist.

## Decision

The projections arc runs beside M10. The arc of [roadmap.md](../roadmap.md#projections) runs beside
M10, after its own design review (D289): `CDelta.Projection.CSharp` gains its C# mode and
`CDelta.Projection.Zig` is written, both in C# like the rest of the compiler until their turn in the
port order of D334, where they are last and so are ported once, already finished.

## Consequences

Not recorded.
