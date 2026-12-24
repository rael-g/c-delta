# 303. Pointers to values of the caller's type

Date: 2026-12-11

## Status

Accepted

Amended by [341. Struct constraint of typed pointers in the CΔ projection](0341-struct-constraint-of-typed-pointers-in-the-c-projection.md)

Amended by [347. Tables chosen at run time and contexts kept past the call](0347-tables-chosen-at-run-time-and-contexts-kept-past-the-call.md)

## Context

A library may hand back a `void` pointer to one value whose type the caller chose when it stored it:
a component's memory, a user value of a registry, a slot of a table keyed at run time.

## Decision

A pointer to a value of the caller's type is a generic `ref`. `ann.typed` says so of a `void`
pointer return or parameter. The projection makes the function generic over `T : unmanaged`: a
return is `ref T`, a null one `Unsafe.NullRef<T>()` when `ann.optional`, checked with
`Unsafe.IsNullRef` as a lookup of the std is; a parameter is `ref T`, or `in T` for a `const`
pointer, its address passed.

## Consequences

That the value is a `T` is the caller's word, as in the C call.
