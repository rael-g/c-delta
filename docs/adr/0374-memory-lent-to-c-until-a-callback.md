# 374. Memory lent to C until a callback

Date: 2026-12-30

## Status

Accepted

## Context

A stream's `read_at(dst, ..., completion)` writes `dst` until its completion runs, after the
call returns. A sequence parameter is projected in C# as a span pinned with `fixed` for the call
only, so the collector may move an array C still writes, which corrupts memory silently. In CΔ
nothing moves, but nothing says how long the caller must keep the memory.

## Decision

- `ann.lent(until)` on a pointer parameter, with or without `ann.sequence`: C uses the memory after
  the call returns, until the callback `until` has returned, `until` a function pointer parameter
  of the same function whose context has `scope: once`. Another `until` is `CD6017`.
- In CΔ and Zig the form is unchanged, and the caller keeps the memory alive and unmoved until that
  callback returns.
- In C# the parameter is `Memory<T>`, or `ReadOnlyMemory<T>` for a `const` pointee, pinned with
  `Pin()`; the projection keeps the `MemoryHandle` beside the delegate's `GCHandle` and disposes it
  after the `until` callback returns, or when the call fails.
- In C#, a parameter that a declaration says C keeps past the call, with `ann.kept`, is refused as
  `ann.kept` unless `ann.lent` says what ends the loan, instead of being pinned for the call only.
- With no annotation, a pointer C keeps past the call is a broken contract, as it is in C.

## Consequences

`read_at` and `write_file` are projected in C# as well, and the C# projection never pins memory C keeps for the call only: it pins
what `ann.lent` bounds and refuses what has no end.
