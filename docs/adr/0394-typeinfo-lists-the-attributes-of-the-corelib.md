# 394. TypeInfo lists the attributes of the corelib

Date: 2026-12-31

## Status

Accepted

Amends [225. Layout of optionals, unions and arrays in TypeInfo](0225-layout-of-optionals-unions-and-arrays-in-typeinfo.md)

## Context

A hook of the std reads `[Handled]` and other corelib attributes to generate code for the types
that carry them (D380), and `TypeInfo.Attributes` left every corelib attribute out.

## Decision

`TypeInfo.Attributes` lists the attributes of the corelib as it lists any other. `Flags` stays a
member of `TypeInfo`.

## Consequences

Not recorded.
