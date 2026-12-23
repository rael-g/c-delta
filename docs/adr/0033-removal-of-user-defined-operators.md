# 33. Removal of user-defined operators

Date: 2026-11-24

## Status

Superseded by [143. Operators and explicit conversions on user types](0143-operators-and-explicit-conversions-on-user-types.md)

## Context

Not recorded.

## Decision

User-defined operators are removed, including on generic math interfaces.

## Consequences

Generic arithmetic works on primitives through corelib interfaces.
