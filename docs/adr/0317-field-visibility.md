# 317. Field visibility

Date: 2026-12-17

## Status

Accepted

## Context

D136 made every field public, so the state of a type could not be hidden: a program could read
`Names._allocator` of a `List` and allocate through it, and completion offered every field of the
std. A leading `_` marked what was not contract, but only by convention, while C# already has the
modifier for it and lowering to C does not depend on it.

## Decision

Fields take a visibility, as in C#. Fields take `public`, `internal`, `private` and `file` like any
member, with `private` the default; `CD1025` is retired. A struct's layout still includes every
field, so its size, its C header and its projection are unchanged; visibility only limits which CΔ
code names a field. A field that is not part of its type's contract is `private`, or `internal` when
other types of its package use it.

## Consequences

Not recorded.
