# 159. Debugging in CΔ terms

Date: 2026-11-25

## Status

Accepted

## Context

Not recorded.

## Decision

Debugging shows CΔ, not the generated C. The IR knows every type, error name and union member, so
the build writes formatters for GDB, LLDB and Visual Studio from it.

## Consequences

Not recorded.
