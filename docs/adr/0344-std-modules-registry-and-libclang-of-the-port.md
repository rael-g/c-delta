# 344. Std modules, registry and libclang of the port

Date: 2026-12-24

## Status

Accepted

Amends [334. Port order starting with the IR](0334-port-order-starting-with-the-ir.md)

Amended by [349. The SHA-2 of Std.Crypto](0349-the-sha-2-of-std-crypto.md)

Amended by [355. An import reads the builtin headers of its own libclang](0355-an-import-reads-the-builtin-headers-of-its-own-libclang.md)

## Context

The order of ADR 334 ports `Diagnostics`, then `Toolchain`, `Driver` and `Cli`, then `Frontend.C`.
Their C# reads JSON, hashes with SHA-256, downloads packages over HTTPS, opens zip archives and
reads XML project files, and the std has none of these; std.md lists most of them as later
modules over C libraries, with no XML at all. The registry of codes lives in
`docs/compiler/diagnostics.md`, outside the package of `Diagnostics`, while a compilation hook
reads only the `CDeltaInput` files of its package. And the native `Frontend.C` has no stated way
to reach libclang.

## Decision

The port is the real program that makes those modules enter the std: `Std.Json`, `Std.Compress`
with zip archives, the SHA-2 of `Std.Crypto` and `Std.Net` with TLS come in M10 over the
libraries std.md names, with `Std.Xml`, a reader over Expat, and `Std.Net.Http`, a `GET` client
written in CΔ over `Std.Net` and `Std.Compress`, before `Toolchain` is ported. A `CDeltaInput`
outside the project directory is read where it is, and a project with one does not pack, as with
any item outside it, so the hook of `src/native/CDelta.Diagnostics`, which is part of `cdc` and
never a package, reads the registry from `docs/compiler/diagnostics.md`, the one normative copy. The native `Frontend.C` imports `clang-c/Index.h` like any C header and
links the pinned libclang as a shared library carried beside `cdc`.

## Consequences

M10 gains a bullet of std modules before `Toolchain`, each tested against its library as D343
asks. The registry is never copied. `Frontend.C` uses the same import a user does, so its port
exercises the C import on the largest header CΔ reads.
