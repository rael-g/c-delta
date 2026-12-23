# 212. Hash and equality in std.md

Date: 2026-12-04

## Status

Accepted

## Context

The hash is observable through `GetHashCode` and fixed so that tables built at comptime stay valid,
so its constants are part of the surface and two implementations must agree on them.

## Decision

std.md fixes the hash exactly and gives every kind of value an equality or a diagnostic. Values with
identity, such as delegates and interface values, compare by address as pointers do, and a struct
whose fields overlap has no meaning field by field, so it is refused instead of compared by
whichever field is read. `EqualityComparer<T>` implements `IEqualityComparer<T>` so that the default
table is the general one with the default comparer.

## Consequences

Not recorded.
