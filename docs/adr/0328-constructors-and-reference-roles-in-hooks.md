# 328. Constructors and reference roles in hooks

Date: 2026-12-18

## Status

Accepted

## Context

`CDelta.Composition` builds each service through its public constructor and refuses a composition
that leaves its local, but a hook saw neither: `Methods` lists no constructor, and a `ReferenceInfo`
says where a type is used, not how. Both are facts of the program that any hook may need, so the
reflection of comptime gains them for every hook rather than the compiler learning about
compositions.

## Decision

A hook sees constructors and the role of each reference. `TypeInfo.Constructors` lists the
constructors a struct declares, as `MethodInfo` values named `.ctor` with their parameters and their
`Passing`. `ReferenceInfo.Role` says what a use of a type is: its declaration, a creation, the type
of a local, of a parameter, of a field or of a return, a type argument, named or inferred, or
another use. A composition is a `ref struct`, so Roslyn already refuses to capture it, box it or
hold it in a field outside a `ref struct`, and the hook refuses the roles that would let it leave
its local. `Factory<T>` is a type of the package that holds the function the hook writes and an
opaque reference to the composition, which the type that receives it cannot reach through it.

## Consequences

Not recorded.
