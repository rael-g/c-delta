# 2. Sources of missing meanings

Date: 2026-11-24

## Status

Accepted

## Context

Not recorded.

## Decision

Missing meanings come from intrinsics, attributes and reused C# names, in this order of preference:
an existing C# name with that meaning, a CΔ attribute, a CΔ intrinsic. Examples: `DllImport` for
externs, `Unsafe.SkipInit` for undefined, `[Export]`, `Defer`.

## Consequences

Not recorded.
