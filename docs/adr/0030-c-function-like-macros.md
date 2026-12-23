# 30. C function-like macros

Date: 2026-11-24

## Status

Accepted

## Context

Not recorded.

## Decision

C function-like macros are not imported automatically; `[CMacro]` declares them, in every form. A
macro has no type, so its signature is written by hand, but no shape is out of reach: a `ref`
parameter is the lvalue the macro writes, a `void` one is a statement, a generic one is instantiated
like any generic with each expansion checked by the C compiler, and a template spells the macros
that take types or are not shaped like a call.

## Consequences

Macros that declare need nothing, since the header is read after preprocessing.
