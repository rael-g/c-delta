# 308. Panics on running out of memory

Date: 2026-12-16

## Status

Accepted

Amends [26. No allocation by the language](0026-no-allocation-by-the-language.md)

## Context

D026 made memory that runs out a `Result` where allocating is the purpose, and code that only
uppercases a word or builds a path carried a `Try()` for a failure it cannot handle: where most code
runs, an allocation that fails leaves the process killed later anyway, and the programs that recover
from it are few and know it.

## Decision

Running out of memory panics, and a `Try` twin reports it. Running out of memory panics, as in C#,
Go and Rust; every allocating member carries `[AllocationPanic]`, so `AllocationPanics` set to
`Deny`, the default on `freestanding`, still turns each such call into a compile error. A member
whose purpose is to allocate or to reserve has a twin `Try<Name>` returning
`AllocError.OutOfMemory`, so code that must survive reserves first and then works within its
reservation, or formats into a buffer it owns. `IAllocator` keeps returning a `Result`: an allocator
reports, the std decides.

## Consequences

Not recorded.
