# 307. Arrays converted to spans as stack memory

Date: 2026-12-16

## Status

Accepted

Amends [128. Pointer form of stackalloc](0128-pointer-form-of-stackalloc.md)

## Context

A scratch buffer, `char buf[32]` in C, took a declared `[InlineArray]` struct, a local of it and a
conversion, since a span is not a ref struct and Roslyn converts `stackalloc` only to one (D128).

## Decision

`new T[n]` converted to a span is stack memory. `new T[n]` where it converts to a span is stack
memory of the function, so `Span<byte> buffer = new byte[32];` is one line of C#. It is zeroed and
placed as a `stackalloc` is, new memory per evaluation inside a loop, so two spans of two
evaluations never share storage as two C# arrays never do; returning it is `CD2006`, the one way a
span outlives its function in C#. An array that is not a span stays removed.

## Consequences

Not recorded.
