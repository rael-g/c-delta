# 376. Align is removed

Date: 2026-12-31

## Status

Accepted

Amends [316. Fixed-size arrays](0316-fixed-size-arrays.md)

## Context

316 removed `[InlineArray]` and `fixed` buffers, on the condition that `[Align]` and `[InlineArray]`
both cease to exist. `[Align]` was still an attribute of the corelib.

## Decision

`[Align]` is removed. A CΔ struct or field gets its natural alignment, as in C#; alignment beyond it
is asked of the allocator; a C struct read from a header keeps the alignment C gives it.

## Consequences

`CD6014` is retired. The IR asks no alignment of a struct or a field, and the version of its binary
format is 2.
