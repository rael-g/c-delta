# 34. Fixed-size data

Date: 2026-11-24

## Status

Accepted

Amended by [316. Fixed-size arrays](0316-fixed-size-arrays.md)

## Context

C# arrays are heap objects; only the static form has a static equivalent.

## Decision

Fixed-size data uses `[InlineArray]`, `fixed` buffers, `stackalloc` and `static readonly` arrays.

## Consequences

Not recorded.
