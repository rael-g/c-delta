# 12. Integer arithmetic contexts

Date: 2026-11-24

## Status

Accepted

## Context

Not recorded.

## Decision

Integer arithmetic has three contexts, as C# has: default, `checked`, `unchecked`. The default
context is illegal behavior on overflow (checked in safe modes), the choice C# already leaves to a
build option. `unchecked` wraps, `checked` always traps.

## Consequences

Not recorded.
