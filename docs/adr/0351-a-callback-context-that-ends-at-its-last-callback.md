# 351. A callback context that ends at its last callback

Date: 2026-12-24

## Status

Accepted

Amends [267. Annotation vocabulary](0267-annotation-vocabulary.md)

Amended by [371. A C callback is a delegate with the C ABI](0371-a-c-callback-is-a-delegate-with-the-c-abi.md)

## Context

A projection that frees a callback's context by itself, as C# frees a `GCHandle`, must learn
from C when no callback will run again. `once` (D267) said the callback is called exactly once
after the function returns, which a job system or a queue cannot promise: its work may run before
the call returns, on another thread, and a cancelled job never ran its callback. The asynchronous C
APIs of thread pools, kernel I/O queues and GPU command queues promise one final call instead,
which a cancel makes with a status saying so. A request released before its end gives no such
call, and nothing then tells a projection when to free.

## Decision

`once` means that once the function has succeeded, the callback `last` names, or the only one,
is called exactly once, also when the work is cancelled, from the call on and on any thread, every
other callback of the same context being called only before it, and that no callback is called
when the function fails. `last` is a new argument of `ann.context`, needed when it names more than
one callback, as a body run per item and a final call. C# keeps the delegates in one `GCHandle`,
freed by the trampoline of `last` after its delegate returns, or by the call when it fails. CΔ and
Zig pass the caller's object, which the caller keeps alive as long.

## Consequences

Work that a job system or a queue runs later is projected to C# with neither a leak nor a use
after free, and with no wait and no work outside the callbacks. A C API that may skip the final
call, by a cancel or a release before the end, cannot use `once`, and its callback stays refused
until its contract promises the call.
