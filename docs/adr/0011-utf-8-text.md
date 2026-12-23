# 11. UTF-8 text

Date: 2026-11-24

## Status

Superseded by [148. The string type](0148-the-string-type.md)

## Context

This is the one place where CΔ defines what a C# construct is in memory, because C#'s answer (a
UTF-16 heap object) requires a runtime.

## Decision

Text is UTF-8 bytes. `string` exists only as a constant. A literal converts to `ReadOnlySpan<byte>`
and to `byte*` (NUL-terminated).

## Consequences

Not recorded.
