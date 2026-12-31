# 387. A view of references to structs C gives

Date: 2026-12-31

## Status

Accepted

## Context

C hands out lists of pointers to structs it holds, as a return or an output with a count: the
devices of a system, the members of a group. A span of the structs would copy them, and a span of
pointers exposes raw pointers. A list of addresses built by the caller to pass to C would need
memory the projection does not have.

## Decision

- `ann.sequence(count)` of pointers to a struct that is not an owner, a table or a text, as a return
  or an `ann.out` parameter, is `<Struct>Refs`, generated beside the struct: a read-only view over
  the pointers C holds, whose indexer gives `ref T`, and `ReadOnly<Struct>Refs` for a `const`
  pointee, whose indexer gives `ref readonly T`, as `Span<T>` and `ReadOnlySpan<T>` are. Its
  `Length` is a property, as a span's is.
- The view is valid as a returned span is; null is the empty view, and `count` leaves the
  signature.
- A parameter or a field of that shape is refused as `ann.sequence`, since passing it would need an
  array of addresses the projection would allocate.
- C# has the same view; Zig gives `[]const *T`, or `[]const *const T`.

## Consequences

Lists of structs C keeps are read in place, with no copy and no raw pointer; handing such a list
to C stays raw.
