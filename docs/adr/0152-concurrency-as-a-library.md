# 152. Concurrency as a library

Date: 2026-11-25

## Status

Accepted

## Context

Not recorded.

## Decision

Concurrency is a library: an `IIo` interface passed like an allocator. In order: `Std.Io` with a
thread pool backend, no compiler work; an evented backend over fixed-size stacks (a fixed stack
needs no garbage collector, a growing one does); and only if still needed, `async` and `await` as
the iterator transform, with struct task types, frames as values that never move once started, and
allocation only at spawn. Tasks are structured: a `Task` lives in a `using` declaration, which
cancels and waits on every exit, the error returns of `Try` included, and `CD2002` keeps a value
holding a capturing lambda in its frame, so tasks capture freely with no collector. A task that is
not waited takes a `static` lambda and a copied state; a task's slot, taken at spawn from the
`IIo`'s allocator, is its one allocation. The std has the whole set under the .NET names (threads,
atomics, locks, tasks, data parallelism, channels, concurrent collections), with only the `IIo`
parameter and `Result` new; the primitives sit on the OS, and schedulers, deques, channels and
queues are CΔ. Evented stacks are carved from one reservation of address space and committed on
touch, as the virtual arena does (D174); guard pages are on by default and can be turned off for
scale, since each one splits the mapping the kernel counts. Scheduling steals by default and is per
core for servers, and io_uring is used in batches with registered buffers, which is where servers in
C gain their speed, not in the language. `CD1012` and `CD1015` name what to write instead of `async`
and `lock`.

## Consequences

Code written against it runs blocking, on threads or evented, as its caller chooses, so functions
are not colored. No runtime, no hidden allocation.
