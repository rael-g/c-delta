# 316. Fixed-size arrays

Date: 2026-12-17

## Status

Accepted

Amends [34. Fixed-size data](0034-fixed-size-data.md)

Amended by [376. Align is removed](0376-align-is-removed.md)

## Context

An array inside a struct needed a type of its own per length, `[InlineArray(N)] struct Buf { T _e;
}`, or a `fixed` buffer, only of primitives and only in `unsafe` code.

## Decision

A fixed-size array is written as an array. An instance field `T[]` initialized with `new T[N]` or a
collection expression of constant length is that many elements stored in the struct, as `T x[N]` is
in C; a `static readonly` field holds static data the same way. The field indexes, has a constant
`Length` and converts to `Span<T>`, or `ReadOnlySpan<T>` where the struct is read-only; assigning
the field itself is `CD2014`, since there is no reference to rebind. Copying the struct copies the
elements, where C# would share one heap array between the copies: CΔ has no heap that C# would
collect, so a struct holds its elements and the copy is a value, as everything else in a struct is.
Such a struct needs no declared constructor, since the initializer describes storage, not code: CΔ
does not report `CS8983` for it. Roslyn takes the struct for a managed type, since an array is a
reference in C#; CΔ, which stores the elements, does not report `CS8500` for its address nor
`CS0649` for its array fields, and refuses a write to an element where the struct is read-only with
`CD2015`, as C# refuses one to a field. Roslyn still refuses such a struct for `where T :
unmanaged`, which it decides before CΔ sees the call. A method returning `T[]` runs only at compile
time, where its array becomes static data; called at run time it is `CD4020`. `[InlineArray]` and
`fixed` buffers are not part of CΔ, and the projection of C gives an array field `T x[N]` this form.

## Consequences

Not recorded.
