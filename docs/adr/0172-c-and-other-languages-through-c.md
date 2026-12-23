# 172. C++ and other languages through C

Date: 2026-11-26

## Status

Accepted

## Context

Not recorded.

## Decision

C++ and other languages are consumed through C, never through their own ABI. A generated `extern
"C"` shim lets the C++ compiler resolve mangling, layout and exceptions; an importer of a language's
own interface metadata turns its C ABI into rich declarations.

## Consequences

Either way the result is ordinary IR declarations, so every backend and plugin serves them.
