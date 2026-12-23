# 234. Fallible enumerators

Date: 2026-12-04

## Status

Accepted

## Context

The property is kept only for what `foreach` reads (D209), and `foreach` would drop the error;
`Next()` is the shape `ReadLine` already has, needs no exception to the subset, and has no state
between two calls to get wrong.

## Decision

A fallible enumerator is a `Next()` that returns the item or `null`, not `MoveNext` and `Current`.

## Consequences

Not recorded.
