# 362. A borrowed struct handed out through an output

Date: 2026-12-26

## Status

Accepted

Amends [352. Pointers of returns, outputs and sequences of tables](0352-pointers-of-returns-outputs-and-sequences-of-tables.md)

Amended by [386. Pointers out of the public std](0386-pointers-out-of-the-public-std.md)

## Context

A C function or slot can hand out the address of a struct it keeps through an output, a pointer to
a pointer to that struct: `int (*find)(struct t *self, int key, struct vec **found)`. A returned
pointer to such a struct is `ref T` (D352), but a C# `out` parameter cannot hold a reference, and a
pointer is not a type argument, so neither `out ref T` nor `Result<T*, E>` exists. The one output of
a pointer the projection has, `ann.typed` on a `void` pointer to pointer, is already `out T*` and
stays in the signature when the function has a status.

## Decision

- `ann.out` with `ann.borrowed` on a pointer to a pointer to a struct that is not an owner, a table
  or a text is `out T*` in CΔ and C#, or `out` of a pointer to `const T` for a `const` pointee: the
  address of the struct C holds, valid for the scope `ann.borrowed` names. Zig gives `*T` or
  `*const T`, and `?*T` with `ann.optional`, where any `ann.out` value goes: in the error union
  when the status has one success and this is the one output, or else through a parameter that
  points to it.
- With a status, the parameter stays in the signature and the call answers `Result<Void, <Name>Error>`,
  as for `ann.typed` on an `ann.out` `void` pointer to pointer. A failed call writes null.
- With `ann.optional`, null is a valid answer. Without it, a null C wrote on success is a panic.
- Without `ann.borrowed` or `ann.owned`, the pointer stays refused: whose memory it is is not known.
- The same holds for an `ann.out` parameter of a callback or a slot, which the trampoline writes.

## Consequences

C that hands out a struct it keeps has a form, at the cost of an unsafe pointer in CΔ and C#, the
one form those languages have for an address an output gives.
