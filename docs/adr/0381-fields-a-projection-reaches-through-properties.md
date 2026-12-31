# 381. Fields a projection reaches through properties

Date: 2026-12-31

## Status

Accepted

Amends [300. Projection of data structs](0300-projection-of-data-structs.md)

## Context

D300 read a field whose projection needs more than its bytes with a method named after it and wrote
it with `With<Field>`, which returned a copy, since CΔ had no properties. A C# programmer sets a
field of a struct in place, and properties are kept since D379.

## Decision

A private field of a projected struct is read and written through a property named after it, in
place. Where C# allows no such property, a `ref` it would take or a type parameter, it is read with
a method named after it and written in place with `Set<Field>`.

## Consequences

Not recorded.
