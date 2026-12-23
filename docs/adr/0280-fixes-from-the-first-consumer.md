# 280. Fixes from the first consumer

Date: 2026-12-07

## Status

Accepted

## Context

Not recorded.

## Decision

What KernelEngine, the first consumer, met in cdc is fixed where the documents already decide, and
decided where they did not. A `native` build with `zig` links against the host's glibc and a triple
may name a glibc version, since a program and the libraries built beside it on the host must agree
on it. A class carries one `[Import]`, because its headers are one translation unit, and a second is
`CD6019` rather than a crash. A `static const` object of a header is imported as a read-only field
over the copy each translation unit gets, instead of being skipped silently. `ann.default` takes a
floating value. The rest of what the engine reported are defects against what the documents say:
`uint64_t` imports as `ulong`, a function address converts through the adapter of D269's design, the
parameters of a function pointer field are keyed as those of a callback, and the usage of `cdc`
lists every command the documents define.

## Consequences

Not recorded.
