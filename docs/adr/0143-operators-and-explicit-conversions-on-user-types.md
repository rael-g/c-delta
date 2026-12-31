# 143. Operators and explicit conversions on user types

Date: 2026-11-25

## Status

Accepted

Supersedes [33. Removal of user-defined operators](0033-removal-of-user-defined-operators.md)

Amended by [392. Operators, conversions, indexers and Deconstruct as in C#](0392-operators-conversions-indexers-and-deconstruct-as-in-c.md)

## Context

An operator on a user type is visibly an operation on that type, receives nothing but its operands,
and returns a value, never a `Result`: it can neither allocate behind the caller's back nor fail
silently. Forbidding operators would force every numeric type (vectors, matrices, fixed point,
colors) into the compiler as intrinsics, which does not scale.

## Decision

User types declare arithmetic, bitwise and comparison operators and explicit conversions. Implicit
conversions stay removed because nothing in the text shows the call; `true`, `false`, `++`, `--` and
compound assignment operators stay removed to keep one spelling.

## Consequences

Not recorded.
