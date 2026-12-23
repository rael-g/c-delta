# 9. Spans as ordinary structs

Date: 2026-11-24

## Status

Accepted

## Context

Slices must be storable in structs.

## Decision

`Span<T>` and `ReadOnlySpan<T>` are ordinary structs, not `ref struct`.

## Consequences

Escape checking for them is limited to obvious stack escapes (`CD2006`).
