# 305. Parameters by position in a manifest

Date: 2026-12-16

## Status

Accepted

## Context

Parameter names belong to a header's spelling: glibc writes `__stream`, another libc `stream` or
nothing.

## Decision

A manifest names a parameter by its position too. A manifest that names them breaks on another libc,
so a manifest line may key any parameter by its zero-based position, named or not, and a manifest
meant for several headers of one interface does.

## Consequences

Not recorded.
