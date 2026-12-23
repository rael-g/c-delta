# 174. Virtual arena

Date: 2026-11-26

## Status

Accepted

## Context

Reserving address space and committing it as it is used gives a buffer that grows without moving and
a scope freed in one store, with no new language concept: it is one more `IAllocator`.

## Decision

The std has a virtual arena.

## Consequences

Not recorded.
