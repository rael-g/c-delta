# 156. No silent divergence from C#

Date: 2026-11-25

## Status

Accepted

## Context

A familiar name with a different behavior is worse than a missing one.

## Decision

No silent divergence from C#. A kept construct behaves as in C#, or the difference stops
compilation; at run time CΔ differs only where C# would throw, by panicking. So `string` has no byte
`Length`, `Dictionary` has no inserting indexer, integer to enum conversions are unchecked,
`stackalloc` gets new memory per evaluation, loop captures that would differ are rejected
(`CD2009`), and the default arithmetic context wraps when checks are off instead of being assumed
not to overflow.

## Consequences

Not recorded.
