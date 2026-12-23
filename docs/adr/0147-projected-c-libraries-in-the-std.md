# 147. Projected C libraries in the std

Date: 2026-11-25

## Status

Accepted

## Context

Projection lets a small std close the largest gaps left by the BCL with mature code.

## Decision

The std grows by projecting C libraries that meet CΔ's rules. A library qualifies only with a
permissive license, allocation through per-context hooks, no hidden global state, errors as return
values and reentrancy; otherwise it gives nothing over `[Import]`. Modules needed at comptime, on
freestanding targets or generically stay CΔ.

## Consequences

Not recorded.
