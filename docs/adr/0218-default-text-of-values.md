# 218. Default text of values

Date: 2026-12-04

## Status

Accepted

Amended by [385. Record structs as in C#](0385-record-structs-as-in-c.md)

## Context

Not recorded.

## Decision

Every kind of value has a text without specifier or is `CD4004`. The text is written once and read
by people and by golden files, so each kind gets the text C# or .NET already gives it where one
exists, `True`, a record's `Name { X = 1 }`, a `ValueTuple`'s `(1, 2)`, the float notation of the
invariant culture, so that the compiler writes on CΔ what it wrote on .NET. Fields that start with
`_` are left out because a program relies on nothing about them (D204). Results, errors and values
with identity are refused instead of given an arbitrary text: a result is handled before it is
shown, and an address is written only when a cast asks for it.

## Consequences

Not recorded.
