# 107. libclang as the C reader

Date: 2026-11-24

## Status

Accepted

## Context

Not recorded.

## Decision

libclang reads C, through ClangSharp until the port of D119. ClangSharp is only the binding of
`Frontend.C`: the raw layer of the C# projection is written from the IR, as the import stubs are,
since a second reader of the header could disagree with the IR and would not see its annotations.
What .NET adds is `LibraryImport` with the library name, accessors for bit-fields, and a C shim
built with the package that exports the `static inline` functions and call-like macros P/Invoke
cannot reach.

## Consequences

It also answers sizes, offsets and constant values; nothing of C is reimplemented.
