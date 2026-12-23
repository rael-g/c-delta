# 10. Type of span length

Date: 2026-11-24

## Status

Accepted

## Context

C# semantics, index and range support depend on it.

## Decision

`Span<T>.Length` is `int`.

## Consequences

The cost is a 2^31 element limit per slice.
