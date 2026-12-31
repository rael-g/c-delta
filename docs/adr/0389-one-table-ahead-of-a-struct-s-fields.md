# 389. One table ahead of a struct's fields

Date: 2026-12-31

## Status

Accepted

## Context

A table of the form `self`, `object` or `context field` is found at the address C holds: a CΔ
struct implementing it carries a copy of the table, or a pointer to a static table, ahead of its
fields. Two such interfaces on one struct would both need that place.

## Decision

A CΔ struct implements at most one interface projected from a table of the form `self`, `object` or
`context field`. A second is `CD6027`, at the struct, and goes on a struct of its own.

## Consequences

A type that answers two such tables is two structs, one per table, which may reach shared state
through a handle.
