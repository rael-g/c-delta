# 358. Pointers in fields and borrowed values of owned types

Date: 2026-12-25

## Status

Accepted

Amends [267. Annotation vocabulary](0267-annotation-vocabulary.md)

Amended by [390. Handles of owned types end in Handle](0390-handles-of-owned-types-end-in-handle.md)

## Context

Descriptions that C reads and results that C fills hold pointers: to another struct, optional or
lent; to memory of a type the caller chose; to an address no type of the header names, as a
window of the platform; to a list of texts; to a list of such addresses, one per column of a
query. Each of these fields refused its struct. A text the callee owns and replaces through a
pointer to it had no form either, and neither had a lent pointer to a type that has an owner, as a
list of command buffers handed to a queue that does not end them.

## Decision

- A field that points to a struct that is not an owner, a table or a text is read with a method
  named after the field, which returns a reference over what C holds, and written with
  `With<Field>`, which takes a reference the caller keeps alive while C reads it, as a sequence's
  span is; `ann.optional` makes null the null reference. In Zig the field is its pointer type.
- A `void` pointer field with `ann.typed` is read with a method generic over the value's type and
  written with one, since a struct's method can be generic where a table's slot cannot.
- A `void` pointer with `ann.borrowed` and no `ann.typed`, in a field or as the element of a
  sequence, is an address another owns that no type of the header names: an `nint` in CΔ and C#,
  an optional `anyopaque` pointer in Zig, passed back to C as it is.
- A field with `ann.text(depth: 1)` and a sequence is a span of texts in CΔ and Zig, read and
  written as a sequence is; C# reads it decoded and writes it only through the raw struct, as it
  does a text field.
- An annotation of a typedef also holds for what an `ann.out` or `ann.inout` pointer to that
  typedef points to, so a text typedef makes such a pointer a text output or a replaced text.
- A text with `ann.inout`, a pointer to a `char` pointer, is a reference to a `CString` in CΔ and
  a pointer to the text in Zig; C# refuses it, as it refuses a text sequence C may write.
- A lent pointer to a type that has an owner is a handle, as a lent pointer to an opaque type is
  (D354), named `<Name>Ref` when the owner already takes `<Name>`; a sequence of them is a span of
  handles. Receiving a handle never ends the value.

## Consequences

Descriptions with nested structs, typed payloads, platform handles and lists of texts are built
and read in every language, and lists of values that their owners end are handed over without
taking ownership. A reference written into a field is the caller's to keep alive, which the
projection does not check, as for the span of a sequence.
