# 213. First Std.Collections

Date: 2026-12-04

## Status

Accepted

## Context

The derived rules give the signatures but not which members exist, and listing them makes the
baseline a review instead of a guess.

## Decision

The first `Std.Collections` is listed in std.md, enumerates in insertion order, and allocates only
through `Add` and `EnsureCapacity`. A constructor with a capacity would allocate where no `Result`
can come back, so reserving is `EnsureCapacity`; `List<T>.Items` was a public field whose write
broke the list, so the span is `AsSpan()`, as .NET's `CollectionsMarshal` gives it. A dictionary key
the indexer does not find is illegal behavior as an index out of range is, which reconciles the
derived rules with D150.

## Consequences

Insertion order makes output and golden files the same on every run, which the compiler of M10
needs.
