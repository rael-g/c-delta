# 390. Handles of owned types end in Handle

Date: 2026-12-31

## Status

Accepted

Amends [358. Pointers in fields and borrowed values of owned types](0358-pointers-in-fields-and-borrowed-values-of-owned-types.md)

## Context

A lent pointer to a type that has an owner is a handle named `<Name>Ref` when the owner takes
`<Name>` (D358), and a list of references to structs C gives is `<Struct>Refs` (D387). The two
names read as one family, though one is a value that never ends what it names and the other a view
of pointers.

## Decision

The handle of a type whose owner takes `<Name>` is `<Name>Handle`, as its pointer is the field
`Handle`.

## Consequences

`Ref` names only the view of references, and a handle reads as one wherever it appears.
