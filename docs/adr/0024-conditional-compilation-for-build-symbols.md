# 24. Conditional compilation for build symbols

Date: 2026-11-24

## Status

Accepted

## Context

Roslyn type-checks every branch of a comptime `if`, so code that only exists on one platform needs
`#if` or a per-OS file.

## Decision

`#if` is kept for build symbols only.

## Consequences

Not recorded.
