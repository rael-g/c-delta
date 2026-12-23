# 286. Checks of the debug allocator

Date: 2026-12-07

## Status

Accepted

## Context

`DebugAllocator` only counted its blocks, while the language promised that it finds double frees and
uses after free.

## Decision

The debug allocator checks what it promises. It now marks each block, guards both its ends, keeps
freed blocks filled in quarantine until `Dispose` so no address is reused, and records where each
block was allocated, so a misuse is a panic at the call that made it or at `Dispose`, and a leak
names its allocation. `StackTrace.Capture` joins the corelib for it
([std.md](../std.md#debug-allocator)).

## Consequences

Not recorded.
