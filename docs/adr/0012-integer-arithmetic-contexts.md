# 12. Integer arithmetic contexts

Date: 2026-11-24

## Status

Accepted

Amended by [156. No silent divergence from C#](0156-no-silent-divergence-from-c.md)

## Context

Not recorded.

## Decision

Integer arithmetic has three contexts, as C# has: default, `checked`, `unchecked`. The default
context is illegal behavior on overflow (checked in safe modes), the choice C# already leaves to a
build option. `unchecked` wraps, `checked` always traps.

## Consequences

Not recorded.
