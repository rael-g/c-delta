# 284. C function tables as interfaces

Date: 2026-12-07

## Status

Accepted

## Context

Not recorded.

## Decision

A C table of function pointers is a CΔ interface. The projection of an `ann.table` struct is an
interface, used as any interface is, with no adapter in sight, whichever of the three ways a slot
finds its object the table states: the table is the object and the slot takes it as `self`; a
context pointer travels beside the table or in one of its fields and the slot takes the context; or
the object holds a pointer to a shared table and the slot takes the object. Only the representation
of `Interface<I>` follows the form: a pointer to the table, the fat pointer of every interface
value, or a pointer to the object, and a CΔ struct implementing it holds a copy of the table,
nothing, or a pointer to a static table. An optional slot is a method with a default body, run when
the slot is null or, with `ann.table(size)`, lies past the size the table declares
([compiler/projection.md](../compiler/projection.md#tables)).

## Consequences

Not recorded.
