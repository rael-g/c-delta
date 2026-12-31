# 372. A context reaches the callbacks of the items of a list

Date: 2026-12-30

## Status

Accepted

Amended by [384. Callbacks of a struct are delegate properties](0384-callbacks-of-a-struct-are-delegate-properties.md)

## Context

A descriptor may carry a context and a list of items, each with a function pointer that takes that
context: a node type's `user_data` and its `handlers`, each handler's `on` given the node type's
`user_data`. `ann.context(callback)` named fields of the same struct only, so such an item stayed a
raw function pointer. Each item calls a function of its own, so the items cannot be methods of the
struct's interface.

## Decision

- `callback` of `ann.context` may name a function pointer field of the element of a sequence field
  of the same struct, as `handlers.on`; the element's function then receives the struct's context.
- The element is projected beside its own form as `<Element><T>`, generic over `T : struct`, of
  the same layout, whose function field is `delegate*<ref T, ...>`: a CΔ function taking `ref T`
  has the C ABI of one taking the context pointer.
- The struct gets `With<Context><T>(ref T value, ReadOnlySpan<<Element><T>> <field>)` where
  `T : struct, I<Name>`, which sets the context, the slots and the sequence at once, so the items
  and the context are of one type. The value and the items must outlive the scope of the
  `ann.context`.
- In C#, the element's function field is `delegate* unmanaged[Cdecl]` taking the context as
  `nint`, and `With<Context>` takes a `<Name>Base` and the items; in Zig, `<Element>Of(T)` and
  `with<Context>(comptime T: type, value: *T, items: []const <Element>Of(T))`.

## Consequences

A node type's handlers are written in CΔ over the projection, typed by the node's struct.
