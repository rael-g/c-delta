# 260. libc in synthetic code

Date: 2026-12-05

## Status

Accepted

## Context

A test build stopped because its runner called `printf`, which the program also declared with
another signature.

## Decision

Synthetic code reaches libc only through the helpers of `<PackageName>.libc.c`. The program's unit
already declares no libc name for that reason; the test runner now follows the same rule, with one
more helper that writes to standard output.

## Consequences

Not recorded.
