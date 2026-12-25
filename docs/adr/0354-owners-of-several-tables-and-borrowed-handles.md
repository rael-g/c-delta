# 354. Owners of several tables and borrowed handles

Date: 2026-12-25

## Status

Accepted

Amends [267. Annotation vocabulary](0267-annotation-vocabulary.md)

## Context

An owner is named after the struct it ends and holds the table value it came from, so a struct
that two tables hand out, each ending it with a slot of its own, had no owner, and both slots were
refused. A pointer to an opaque type that another owns, as a request a device hands out and keeps,
had no form either: it was refused as a raw pointer, though `ann.borrowed` says who owns it.

## Decision

- A struct that more than one release ends has one owner per release. The owner of a release slot
  is named after its table and the struct, `<Table><Name>`, and holds that table's value as
  `Source`; the owner of a release function keeps the struct's name. A struct with one release
  keeps the owner it has.
- A pointer to an opaque type that is not `ann.owned` anywhere, with `ann.borrowed` where it is
  handed over (a return, an `ann.out` parameter, a field or a parameter of a callback), is a
  handle: a struct named after the type that holds the pointer, as an owner holds it, and has no
  `Dispose`. Every pointer to that type is the handle, `ann.optional` makes it optional, and a
  function whose first parameter is it is its method, as for an owner.

## Consequences

A value handed out by several tables, and a handle another owns, can be passed and returned
through every language without a raw pointer. The handle carries no lifetime of its own: it is
valid for the scope `ann.borrowed` names, which the projection does not check.
