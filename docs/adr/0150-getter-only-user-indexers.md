# 150. Getter-only user indexers

Date: 2026-11-25

## Status

Superseded by [392. Operators, conversions, indexers and Deconstruct as in C#](0392-operators-conversions-indexers-and-deconstruct-as-in-c.md)

## Context

`x[i]` reads as element access of a type the reader sees, like an operator; a setter would hide
insertion, and insertion allocates.

## Decision

User indexers have a getter only, by value or by `ref`. A collection whose C# indexer setter
inserts, as `Dictionary`, gets a value getter, so the assignment does not compile.

## Consequences

Not recorded.
