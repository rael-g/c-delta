# 295. General allocator

Date: 2026-12-09

## Status

Accepted

Amended by [350. Allocators shared between threads](0350-allocators-shared-between-threads.md)

## Context

`Heap.C()` is a different allocator on each OS: glibc's fragments under threads and keeps memory it
no longer uses, musl's trades speed for size, and Windows' changes with its version, so the same
program behaves differently on each, and a freestanding target has none.

## Decision

The std has a general allocator of its own, over pages of one size class. The std gets
`GeneralAllocator`, written in CΔ over pages from the OS or from a region the program gives:
segments aligned to their size, so `Free` finds a block's page by masking its address; pages of one
size class each, a class every quarter of a power of two; each page with its own free lists, so
freeing is a push and allocating a pop. It is the allocator the std recommends; `Heap.C()` stays,
required for memory C allocates or frees. Every structure is laid out for a heap per thread and for
a free from another thread. It is accepted against `Heap.C()` on glibc, musl and Windows by a
benchmark kept in the repository.

## Consequences

Not recorded.
