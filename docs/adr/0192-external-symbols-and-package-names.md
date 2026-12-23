# 192. External symbols and package names

Date: 2026-11-27

## Status

Accepted

## Context

Not recorded.

## Decision

Only exports and two libc helpers are external symbols, and a package name has one form. Every
package is compiled into one translation unit, so every name that is not an export is `static` in
it, and two CΔ static libraries link into one C program; splitting the unit later must keep it so,
by linking the units of a package into one object with local internal symbols. The libc helpers of
D129 live in another unit and keep external linkage, so their names carry the package. A
`PackageName` is limited to what linker flags, `pkg-config` files and package ids accept, a name
derived from a file or directory is coerced into that set instead of rejected, so `cdc my-tool.cs`
keeps working, and where the name reaches C it is written with the injective `_xHH` escape of the
backend, replacing the guard of upper case and `_`, under which `my-lib` and `my_lib` collided.
Exports and the C of static dependencies stay external, as in C: two outputs that carry one such
dependency collide, and the fix is `Dynamic` or `System` linkage for it.

## Consequences

Not recorded.
