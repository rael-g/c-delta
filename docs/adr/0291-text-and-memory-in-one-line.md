# 291. Text and memory in one line

Date: 2026-12-07

## Status

Accepted

## Context

Writing the guide's examples showed CΔ longer than C# in three places that are gaps of the std, not
of the language: splitting a line into fields, iterating lines, and making an arena.

## Decision

The common case of text and memory takes one line. `Split` gains a form that fills a span of
`string` the caller gives, since .NET's split into ranges cannot index a `string` (D156);
`EnumerateLines` keeps .NET's name; `Heap.C()` and `Heap.Page()` are interface values over the
stateless allocators, and `Heap.Arena()` an arena that keeps its state in its own first block, so
`using IArena memory = Heap.Arena(Heap.C());` needs no variable to anchor it. For it an interface
value converts implicitly to an interface its interface extends, as in C#, copying no object.

## Consequences

Not recorded.
