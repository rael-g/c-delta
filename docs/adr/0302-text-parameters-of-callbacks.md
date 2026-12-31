# 302. Text parameters of callbacks

Date: 2026-12-11

## Status

Accepted

Amended by [371. A C callback is a delegate with the C ABI](0371-a-c-callback-is-a-delegate-with-the-c-abi.md)

## Context

Refusing the callback, and the function that takes it, left a logger or a visitor of keys raw for a
parameter every projection already knows how to read.

## Decision

A text parameter of a callback is a `string`. A callback receives a text as a function returns one:
a `string` over the bytes up to the NUL, valid during the call, `string?` when `ann.optional`.

## Consequences

Not recorded.
