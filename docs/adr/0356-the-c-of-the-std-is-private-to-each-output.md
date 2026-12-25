# 356. The C of the std is private to each output

Date: 2026-12-25

## Status

Accepted

Amends [162. Source dependencies between packages](0162-source-dependencies-between-packages.md)

## Context

The CΔ code of an output is `static` but for its exports, so two CΔ libraries link into one
program. The C libraries the std vendors were compiled as a package's C is, with external symbols.
Two static CΔ libraries that use one of them then define the same symbols: a link that pulls both
copies fails, and when the two carry different versions of the std the link order decides whose
code each library runs, silently. A static CΔ library with such C could not be linked into a
shared library either, and a user's own copy of the vendored library collided with it. A user
cannot give the std another linkage, as the rule asks of a package whose C collides.

## Decision

- The C of the std is private to each output. Each of its external names is renamed, at compile
  time, with a prefix of the output's own, `<Package>_<hash>_`: the package name with every
  character that cannot be in a C identifier replaced by `_`, then the first eight hexadecimal
  digits of the SHA-256 of the package name, so two package names never share a prefix.
- The std's C is compiled with hidden visibility in every output, so no output exports it.
- The renaming is a header the build generates from the list of the std's external names, forced
  into each of the std's C units and into the generated C that calls them, and carried with the
  sources when the build emits C for another build system.
- The C of packages is unchanged: it stays external, and a collision is still resolved by its
  linkage.

## Consequences

Static CΔ libraries that use the same module of the std, of the same or of different versions,
link into one program in any order, each running its own copy, and into a shared library. Each
output carries its own copy, so a program of several such libraries is larger by one copy each.
A debugger and a native backtrace show the prefixed names.
