# 300. Projection of data structs

Date: 2026-12-11

## Status

Accepted

Amended by [381. Fields a projection reaches through properties](0381-fields-a-projection-reaches-through-properties.md)

## Context

A plain struct used raw keeps its C name and its raw members: an enum field stays the raw enum, a
text field a `char` pointer, so code casts what the functions around it already project. A plain
struct of a neutral library, a rectangle or a descriptor, is a value type with the names and types
of its projection.

## Decision

A struct of data is projected. Every struct that is not an owner, a table or a union is projected as
a struct of the same layout, named and typed as the projection names and types the rest: a field
whose projected type has the C field's layout, an enum, a `CString`, an owner, a table's interface
value, another projected struct, is a public field; a field whose projection needs more than its own
bytes, a sequence over a pointer and a count, a `bool` over an integer, is private, read with a
method named after it and written with `With<Field>`, which returns a copy, since CΔ has no
properties (D153); an `ann.hidden` field is private. A field no annotation gives a form refuses the
struct as `raw pointer`, and the raw struct stays where it is used; a bit-field, a flexible array
member or a layout of its own, which a CΔ struct cannot hold, refuses it as `layout`. A function
pointer field that shares its name with the method D298 gives the struct is `<Name>Slot`, since a C#
field hides a method of its name. The `type` option still replaces a struct with a CΔ type of its
own.

## Consequences

Not recorded.
