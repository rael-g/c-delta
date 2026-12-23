# 16. Throw for panics only

Date: 2026-11-24

## Status

Accepted

## Context

Not recorded.

## Decision

`throw` survives only as `throw Panic(...)` and `throw Unreachable()`.

## Consequences

It gives the noreturn flow analysis of C# for free.
