# 182. Lowering of C parity capabilities

Date: 2026-11-26

## Status

Accepted

## Context

Not recorded.

## Decision

Each capability of C parity lowers to what C already has. `[Align]` lowers to `_Alignas`,
`[NoAlias]` to a `restrict` parameter, `[Interrupt]` to the target's interrupt attribute for a kind
the target has, `[Section]` to the section attribute, kept when nothing refers to it, and `[Weak]`
to a weak definition, through `/alternatename` on MSVC. `[Naked]`, whose body is only `Asm`, waits
for `Asm`. Against CΔ code a weak export is replaced in the compiler, since the whole program is
known and one C translation unit cannot hold a weak and a strong definition of one name; only
against C does weakness reach the linker. `[Weak]` replaces the enum of `[Linkage]`, whose `Strong`
was the default and whose `Internal` is what every symbol not exported already is.

## Consequences

Not recorded.
