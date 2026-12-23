# 294. Page mode of the debug allocator

Date: 2026-12-09

## Status

Accepted

Amends [286. Checks of the debug allocator](0286-checks-of-the-debug-allocator.md)

## Context

D286 checked at `Free` and at `Dispose`, so a write after free was found late and a read after free
never, and a report named who allocated a block but not who freed it. The debug allocators of other
systems programming languages catch the same set at best, and miss overflow and use after free of
small blocks.

## Decision

The debug allocator stops a misuse at the instruction that makes it. The debug allocator gains a
page mode: each block ends against a page no one may touch, and a freed block's pages become
untouchable until `Dispose`, so an access past the end or after free faults at the instruction. The
runtime turns an access fault into a panic in every safe build, and asks the debug allocators
whether the address is theirs, so the panic says what the access was and gives the frames of the
block's allocation and of its free. Page mode is the allocator of every test, where its cost of two
pages a block does not matter; the cheap mode of D286 stays for programs. Each block also keeps the
frames of its `Free`, so every report gives them. A test of the paths where allocating fails is one
call, `Testing.CheckAllocationFailures`, which runs the test once to count its allocations and then
once for each, failing that one, each run on a debug allocator of its own, so a failure path that
leaks, frees twice or touches a freed block is caught as such, with the frames of the allocation
that was made to fail.

## Consequences

Not recorded.
