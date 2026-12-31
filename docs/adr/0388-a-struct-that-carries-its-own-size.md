# 388. A struct that carries its own size

Date: 2026-12-31

## Status

Accepted

## Context

A C library that grows a struct across versions reads a field the caller fills with the struct's
size, to know which fields the caller has. A caller that forgets it, or fills it with the size of
another version, makes the library read past the struct, and a struct the library writes back holds
the size its own version declares.

## Decision

- `ann.size(field)` on a struct names the integer field that holds its size in bytes. The field is
  private in CΔ and C#, as with `ann.hidden`; Zig, which cannot hide a field, keeps it.
- Wherever CΔ hands such a struct to C by value or by `const` pointer, as an argument, or a return
  of a slot, an export or a callback, the projection passes a copy whose `field`, and that of every
  struct with `ann.size` the copy holds in a field, holds the struct's size, whatever it held.
- Wherever CΔ writes one into memory C gave, as an output of a slot, an export or a callback, it
  writes only the first bytes the size there declares and leaves that size, each struct with
  `ann.size` held in a field by its own size, so a caller built against an older, smaller struct
  gets the fields it knows.
- A struct C gives keeps the size C wrote. Passed to C another way, in a sequence or by a pointer C
  may write through, such a struct is refused as `ann.size`.

## Consequences

Versioned structs cross in both directions without the caller writing a size, and an older caller
is answered within the fields it has.
