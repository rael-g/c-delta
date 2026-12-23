# 161. Editions

Date: 2026-11-25

## Status

Accepted

## Context

CΔ follows C# as it evolves without splitting its ecosystem: each package keeps the C# version and
CΔ rules it was written for, the compiler supports every past edition, and packages of different
editions form one program because each is its own Roslyn compilation.

## Decision

Editions per package, meeting in Delta IR. CΔ's own rules change incompatibly only at a new edition,
with code fixes to migrate; the std only grows. 1.0 comes after months of real use, not after a
milestone, and is a reset: nothing from the 0.x releases is carried into it. Editions follow every
C# version, with no preview and no long-term edition, because staying current is the point; the
compiler runs on a long-term .NET (D202), which is independent of the C# version it binds.

## Consequences

Not recorded.
