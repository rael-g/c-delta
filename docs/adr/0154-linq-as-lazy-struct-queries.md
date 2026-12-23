# 154. LINQ as lazy struct queries

Date: 2026-11-25

## Status

Accepted

## Context

Not recorded.

## Decision

LINQ is a std module of lazy struct queries. Each operator is a struct over its source, so a chain
is one value on the stack with no interface and no boxing; only the terminals that need memory take
an allocator. Query syntax stays removed, one spelling per meaning.

## Consequences

`CD2002` follows a capturing lambda into the values that hold it, so a query cannot escape its
frame.
