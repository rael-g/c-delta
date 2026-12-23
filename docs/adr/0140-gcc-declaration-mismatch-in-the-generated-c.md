# 140. GCC declaration mismatch in the generated C

Date: 2026-11-25

## Status

Accepted

## Context

`[DllImport]` prototypes keep the IR's types, the ABI is the same, and the C file stays compilable
without toolchain flags.

## Decision

The generated C silences GCC's built-in declaration mismatch in the file itself.

## Consequences

Not recorded.
