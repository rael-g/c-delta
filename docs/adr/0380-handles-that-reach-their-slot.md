# 380. Handles that reach their slot

Date: 2026-12-31

## Status

Accepted

## Context

`Pool<T>` addressed its slots by a `Handle<T>` of index and generation, so every access went through
the pool, and a stale handle was an error value. A handle kept in a field, in a list or in the
context of a delegate could not reach its object without the pool that made it, and a struct used
through a handle read nothing like a struct.

## Decision

`Handle<T>` is a type of the corelib that the compiler knows, as it knows `Span<T>`. It holds the
address of its slot and a 64-bit generation, so it reaches the slot without the pool. A live slot
never has generation 0.

A struct marked `[Handled]` is used through a handle as through its own value: `boss.Health -= 10`,
`boss.TakeDamage(10)`. A compilation hook in the package of the struct declares on `Handle<T>` a
property returning `ref` for each public field and property of the struct, and a method for each of
its public methods; the compiler implements them:

- a write through a member of a handle checks the generation when it writes, after its right side;
- a `ref` taken from a member of a handle is not assigned to a `ref` local, nor passed to a `ref` or
  `out` parameter (`CD2016`);
- a method called through a handle borrows the slot for the call, and removing a borrowed slot
  panics with `handle in use`.

An access through a stale handle panics with `stale handle`; `pool.Contains(handle)` asks first.

`Pool<T>` is in the std: `new Pool<T>(allocator)`; `Add` returns the handle and panics when memory
runs out; `EnsureCapacity` returns a `Result`; `Remove` returns `false` for a stale handle; `Count`;
`foreach` over the live slots by `ref`; `Dispose`. A slot never moves, so the pool grows by blocks.
A slot whose generation reaches its maximum is retired.

After `Dispose` no handle reaches freed memory. On a target with virtual memory the blocks are
remapped to one shared read-only page of zeros, so a remaining handle reads generation 0 and
panics; on any other target the blocks go to a cache that keeps their generations for later pools.

A delegate of CΔ that captures a handle holds both of its words in its context.

`TypeInfo` gives each field, property and method its visibility, each method whether it returns by
`ref`, and lists the properties of a type.

## Consequences

`CD2016` is new. A handle is 16 bytes on every target.
