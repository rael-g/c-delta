# 239. Flexible array members

Date: 2026-12-04

## Status

Accepted

## Context

It is layout, which `TypeInfo` gives as fields (D225), so `CInterop.Flexible` is CΔ over `Fields`
and the corelib's attributes stay unlisted.

## Decision

A flexible array member is described as the last field of its struct, an `Array` of length `0`.

## Consequences

Not recorded.
