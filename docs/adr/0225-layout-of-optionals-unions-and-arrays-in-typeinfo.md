# 225. Layout of optionals, unions and arrays in TypeInfo

Date: 2026-12-04

## Status

Accepted

Amended by [394. TypeInfo lists the attributes of the corelib](0394-typeinfo-lists-the-attributes-of-the-corelib.md)

## Context

Generic code reads values by offset, so every kind it must read needs offsets; giving them as
`Fields` reuses the struct walk and leaves the layouts free, since the compiler computes the offsets
and no document fixes them.

## Decision

`TypeInfo` describes the layout of optionals and unions as fields, and arrays by `Length` and
`Element()`. An `[InlineArray]` struct is an `Array` because it is used as one, and `Flags` is a
member because the attributes of the corelib are not listed.

## Consequences

Not recorded.
