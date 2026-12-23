# 211. Scope of AllocationPanics

Date: 2026-12-04

## Status

Accepted

## Context

The setting promises that the program cannot panic by running out of memory during growth, and a
promise that a delegate, an interface value, an export or a dependency escapes promises nothing.

## Decision

`AllocationPanics` belongs to the program and covers every way a method is reached. The root
package's value decides, the core checks what is reached after instantiation, and a method that
carries the attribute passes the risk to whoever reaches it instead of reporting its own calls.

## Consequences

Not recorded.
