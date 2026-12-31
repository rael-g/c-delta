# 26. No allocation by the language

Date: 2026-11-24

## Status

Accepted

Amended by [308. Panics on running out of memory](0308-panics-on-running-out-of-memory.md)

Amended by [386. Pointers out of the public std](0386-pointers-out-of-the-public-std.md)

## Context

Memory rarely runs out where most code runs, so making every growth fallible is noise; code that
must survive reserves first, after which `Add` does not allocate, and `AllocationPanics` set to
`Deny`, the default on `freestanding`, makes every call that could panic a compile error.

## Decision

The language never allocates. Every allocating std function takes an `IAllocator`. Where allocating
is the purpose (an allocator's `Alloc`, `Create<T>`, `Dupe`, `EnsureCapacity`), failure is a
`Result`; where it is incidental to another operation (`List.Add`, `Insert`, `StringBuilder.Append`,
a growing `Dictionary`), failure panics, as an unhandled `OutOfMemoryException` ends a C# program.

## Consequences

Not recorded.
