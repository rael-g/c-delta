# 364. The zero value of a union holds no member

Date: 2026-12-26

## Status

Accepted

## Context

A `[Union]` value holds one of its members by value, and `null` or `default` as a union value is
`CD1000`, since a union has no null state. Memory is still zeroed where no member is chosen: the
default of a struct with a union field, `new S()`, an array, memory an allocator zeroes. The
documents did not say what such a union holds, and a tag numbered from zero made it the first
member silently.

## Decision

- The tags of a union's members are numbered from 1. A union whose tag is 0, the zero value, holds
  no member.
- A type pattern on it is false, as on a null interface in C#.
- A `switch` expression with no discard arm on it panics, as C# throws when a switch expression
  matches nothing; a `switch` statement runs no case, as in C#. A discard arm matches it.
- A call of a union method on it is illegal behavior, the panic `null call` in the safe modes, as a
  call through a null interface value is.
- `is I` with an interface `I` is true when the union holds a member that implements `I`; a
  designation of an interface other than the union's own is `CD5001`, and a type parameter as the
  tested type is `CD1000`.
- Two zero values are equal, its hash is `combine(0)`, as an absent optional's, and it formats as
  nothing.
- Writing `null` or `default` as a union value stays `CD1000`: the zero value is only what zeroed
  memory holds.

## Consequences

Zeroed memory never passes for a member. A tag costs nothing more, and C that reads a union through
an export sees the tags from 1.
