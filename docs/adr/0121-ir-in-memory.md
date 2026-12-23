# 121. IR in memory

Date: 2026-11-25

## Status

Accepted

## Context

Not recorded.

## Decision

The IR in memory is interned tables of structs addressed by integer ids, and every declaration has a
unique key. Integer constants are 128 bits, the widest IR integer.

## Consequences

It follows D118 and makes type equality an id comparison.
