# 350. Allocators shared between threads

Date: 2026-12-24

## Status

Accepted

Amends [295. General allocator](0295-general-allocator.md)

## Context

A CΔ library loaded by a host runs on the host's threads, which CΔ did not start, and allocates on
all of them. `Heap.General()` and `DebugAllocator` were single-threaded until the Concurrency arc
(D295), and the arenas and `FixedBufferAllocator` were never to be shared, so such a library could
allocate only through `Heap.C()` and could not run its leak check across threads.

## Decision

`Heap.General()` takes the heap per thread of D295 now, without the rest of Concurrency: a heap
made at a thread's first allocation, whatever started the thread, the free from another thread
onto `remote` atomically, and the segments of an ended thread taken over by the next heap. A
`GeneralAllocator` value stays one heap. `DebugAllocator` locks each operation. The arenas and
`FixedBufferAllocator` move their top by compare and swap and take a block under a lock, so they
may be shared for allocation; `Reset` and `Dispose` stay single-threaded, and work on many threads
keeps one arena per thread.

## Consequences

A library called from any thread uses the recommended allocator and its tests check leaks across
threads, and sharing an arena by mistake no longer corrupts it. An arena used by one thread pays a
compare and swap where it paid an add; the benchmark of D333 measures it, with a run on several
threads. The allocators come after `Interlocked` and need a thread exit callback on each OS.
