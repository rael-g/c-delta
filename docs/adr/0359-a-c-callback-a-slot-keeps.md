# 359. A C# callback a slot keeps

Date: 2026-12-25

## Status

Accepted

Amends [267. Annotation vocabulary](0267-annotation-vocabulary.md)

Amended by [371. A C callback is a delegate with the C ABI](0371-a-c-callback-is-a-delegate-with-the-c-abi.md)

## Context

A callback with `ann.context(scope: owner)` on a slot of a table stays with the table value: a log
route, an audio device's fill function, a scheduled task. CΔ and Zig let the caller keep the
context alive. C# keeps a delegate alive through a handle it frees when the owner it belongs to is
disposed, and a table value has no disposal, so C# refused these slots.

## Decision

- In C#, a slot with a callback of `scope: owner` takes the delegate and gives, as a last `out`
  parameter, a `KeptCallback`, a disposable value that holds the delegate's handle. The caller
  disposes it once C calls the callback no more, as a CΔ caller keeps its context alive as long.
  The projection frees it itself when the call fails.

## Consequences

Tables that keep callbacks are callable from C# as from CΔ and Zig. Disposing the value too early
lets C call a freed delegate, which the projection cannot check, as C cannot.
