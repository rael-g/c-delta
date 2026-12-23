# 134. Bit offsets of bit-fields

Date: 2026-11-25

## Status

Accepted

## Context

Comptime and projections need the exact position; the C compiler still lays them out and the catalog
test compares bit offsets with clang.

## Decision

Bit-fields record their bit offset.

## Consequences

Not recorded.
