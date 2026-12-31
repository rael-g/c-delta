# 352. Pointers of returns, outputs and sequences of tables

Date: 2026-12-24

## Status

Accepted

Amends [267. Annotation vocabulary](0267-annotation-vocabulary.md)

Amended by [362. A borrowed struct handed out through an output](0362-a-borrowed-struct-handed-out-through-an-output.md)

Amended by [386. Pointers out of the public std](0386-pointers-out-of-the-public-std.md)

## Context

Tables of function pointers that a host and its plugins implement on both sides hand out values
that another slot of the same table ends, take arrays of other tables' values, give memory of a
type the caller chose through an output, and return pointers to structs, alone or with a count.
Each such slot was refused, and one refused slot keeps a table from being implemented in any
language. An output text and an optional `const` struct pointer were refused as well, though a
returned text and a `const` struct pointer already had forms.

## Decision

- `ann.owned(release)` on a slot may name a slot of the same table. The owner then holds the
  table value it came from as `Source`, and ends the value through that slot, a method of the
  interface that takes the owner, so an implementation ends what it gave.
- `ann.typed` on a slot's parameter or output is over `byte`, since a C table cannot dispatch a
  generic method; the caller reinterprets the bytes as the type it chose.
- `ann.sequence` may be on a return, its `count` a parameter, read after the call when it is an
  output. The return is a span over what C holds.
- A returned pointer to a struct that is not an owner, a table or a text is a reference over what
  C holds, as a returned text is a view: valid for as long as the C API says, and an owner with
  `ann.owned`.
- `ann.typed` may be on a `void **` output, which gives `out T*`.
- An output `ann.text` is projected as a returned one.
- An optional `const` struct pointer is `T?`, passed as the address of a copy or null.
- A sequence of a table of the `self` or `object` form is a span of interface values in CΔ, passed
  unchanged since those values have the layout of the pointer; C# copies the pointers into a
  buffer, and Zig into a `scratch` slice the caller passes, as Zig hides no allocation. A Zig
  table with a slot that receives such a sequence has no `implement`.

## Consequences

Tables whose only refusals were these forms can be implemented, in Zig except those that receive a
sequence of tables. A returned struct pointer or span
whose C API gives it to the caller to free must carry `ann.owned`, or it is projected as a view and
leaks, as an unannotated owned text already does. Memory with no type, as an allocator's `void *`
return, keeps no form: an allocator table maps to the std's allocator interface or stays raw, a
decision of its own.
