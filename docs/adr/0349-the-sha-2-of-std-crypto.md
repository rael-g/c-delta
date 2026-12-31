# 349. The SHA-2 of Std.Crypto

Date: 2026-12-24

## Status

Accepted

Amends [344. Std modules, registry and libclang of the native compiler](0344-std-modules-registry-and-libclang-of-the-native-compiler.md)

## Context

The comptime and hook caches and `Toolchain`, `Driver` and `Cli` hash with SHA-256 (D344), through
.NET's `SHA256.HashData` and `SHA256.HashSizeInBytes`, and the std had no surface for it.

## Decision

`Std.Crypto` starts with `SHA256`, `SHA384` and `SHA512`, each with `HashSizeInBytes` and
`HashData(source, destination)` as .NET names them, over the BearSSL sources the std carries. A
short destination is illegal behavior; nothing allocates; the incremental form waits for a program
that needs it.

## Consequences

The compiler's hashing ports mechanically. The std carries a C library for the first time, which
the rest of the modules of D344 follow.
