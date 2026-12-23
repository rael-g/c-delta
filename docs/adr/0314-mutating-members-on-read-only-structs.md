# 314. Mutating members on read-only structs

Date: 2026-12-16

## Status

Accepted

## Context

C# runs a member that is not `readonly` on a copy when its receiver is a struct it may not change: a
`readonly` field, `this` in a `readonly` member, an `in` or `ref readonly` value. A `readonly`
method adding to a `List` field added to a copy that C# then dropped, and CΔ, which made no copy,
added to the field: the same source meant two things (D156).

## Decision

A mutating member is not called on a read-only struct. CΔ refuses that call with `CD2013`, so the
source means one thing: the member is made `readonly`, the receiver writable, or the copy explicit.

## Consequences

Not recorded.
