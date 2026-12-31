# 385. Record structs as in C#

Date: 2026-12-31

## Status

Accepted

Amends [218. Default text of values](0218-default-text-of-values.md)

Amends [4. No invisible calls to user code](0004-no-invisible-calls-to-user-code.md)

## Context

`record struct` was removed with every record, though it is a struct: a value with no identity and
no allocation, whose members the compiler writes. A plain struct was written as C# writes a record,
so the text of a value differed from the one C# gives it, and a type that wanted value semantics
wrote its constructor, equality, hash and deconstruction by hand.

## Decision

- `record struct` and `readonly record struct` are kept as in C#: the positional parameters give
  the primary constructor and a property each, and the compiler generates `==`, `!=`, `Equals(T)`
  and `GetHashCode()` over the std's equality and hashing of the members, `with`, `Deconstruct`
  and the text. A member the record struct declares replaces the generated one, as in C#.
  `record` and `record class` stay `CD1002`.
- The text of a record struct is `Name { X = 1, Y = 2 }`, its public fields and properties in
  declaration order, as C# writes a record, and `Name { }` without any.
- The text of a struct that is not a record is the full name of its type, as C# writes a struct
  that does not override `ToString`.
- The `Deconstruct` a record struct generates is the only one: a declared `Deconstruct` stays
  `CD1024`, and a record struct deconstructs and matches positional patterns through it.

## Consequences

Golden texts of plain structs change to their type names. A type with value semantics is one line,
and its text, equality and hash are those C# gives it.
