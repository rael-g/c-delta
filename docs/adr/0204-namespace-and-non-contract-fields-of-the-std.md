# 204. Namespace and non-contract fields of the std

Date: 2026-12-04

## Status

Accepted

Amended by [317. Field visibility](0317-field-visibility.md)

## Context

Fields are public in CΔ (D136), so the state of a type cannot be hidden; the leading `_`, which
marks a private field in C#, shows at every use that the field is not contract, and exempting such
fields from the growth rule of 1.0 lets the std change its representations.

## Decision

Every std type is in namespace `Std`, a module only groups, and a field outside a type's contract
starts with `_`.

## Consequences

One namespace keeps `using Std;` the only import a program needs and lets a module be split or
merged without breaking a program.
