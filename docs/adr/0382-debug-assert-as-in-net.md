# 382. Debug.Assert as in .NET

Date: 2026-12-31

## Status

Accepted

Amends [208. Std surface absent from .NET](0208-std-surface-absent-from-net.md)

## Context

D208 made a false `Debug.Assert` illegal behavior, assumed by the optimizer where safety is off,
where a C# release build removes the call and goes on.

## Decision

`Debug.Assert` is `[Conditional("DEBUG")]`, as in .NET, and the build defines `DEBUG` in Debug
mode. In Debug a false condition panics; in any other mode the call and its arguments are removed.

## Consequences

Not recorded.
