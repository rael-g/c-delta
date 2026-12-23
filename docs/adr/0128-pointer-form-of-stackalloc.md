# 128. Pointer form of stackalloc

Date: 2026-11-25

## Status

Accepted

Amended by [307. Arrays converted to spans as stack memory](0307-arrays-converted-to-spans-as-stack-memory.md)

## Context

Roslyn converts `stackalloc` to a span only when the span is a ref struct, and spans as fields of
ordinary structs (D009 and the slice model) matter more than that shorthand.

## Decision

`stackalloc` has only its pointer form. A span over stack memory is `new Span<T>(p, n)`; constant
data on the stack uses collection expressions.

## Consequences

Not recorded.
