# 341. Struct constraint of typed pointers in the CΔ projection

Date: 2026-12-23

## Status

Accepted

Amends [303. Pointers to values of the caller's type](0303-pointers-to-values-of-the-caller-s-type.md)

## Context

ADR 303 projects a pointer to a value of the caller's type as `ref T` with `T : unmanaged`, and
ADR 316 stores a fixed-size array field in its struct while Roslyn still takes the struct for a
managed type. Together they refuse, with `CS8377`, the very structs the projection of C writes for
`T x[N]` members, so a C library that stores such a struct behind a typed pointer cannot be called
with it. The call itself only needs the address, which `Unsafe.AsPointer` takes from any `ref T`.

## Decision

In the CΔ projection, a function with an `ann.typed` parameter or return is generic over
`T : struct`. Every CΔ struct is a C struct, so any of them may stand behind the pointer. The C#
projection keeps `T : unmanaged`, since there the garbage collector of .NET may move or follow
what a managed struct holds.

## Consequences

A struct with array fields, or with delegates and interface values, can be passed where C takes
a typed pointer. CΔ code over the projection and C# code over its C# twin now differ in the
constraint, so a generic C# helper written for one may not compile for the other.
