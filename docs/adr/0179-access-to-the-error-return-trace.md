# 179. Access to the error return trace

Date: 2026-11-26

## Status

Accepted

## Context

Not recorded.

## Decision

Code reaches the error return trace only through `PrintErrorTrace()`. The intrinsic writes the trace
block to standard error, so `Std.Process.Run` and a `[PanicHandler]` report an error as a failing
`Main` does with no case of the compiler for them. The trace is per thread where libc gives threads,
and one global without libc, where there is no thread-local storage to rely on; an `[Interrupt]`
handler saves and restores its length, so an interrupt never changes the trace of the code it
interrupted.

## Consequences

Not recorded.
