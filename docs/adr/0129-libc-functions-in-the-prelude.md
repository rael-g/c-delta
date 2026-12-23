# 129. libc functions in the prelude

Date: 2026-11-25

## Status

Accepted

## Context

Not recorded.

## Decision

The prelude takes from libc only two functions, in their own translation unit.
`cd_libc_write_stderr` and `cd_libc_abort` live in `<PackageName>.libc.c`; the rest of the prelude
is plain C and builtins. A `[DllImport]` whose name an imported header declares uses the header's
declaration.

## Consequences

Not recorded.
