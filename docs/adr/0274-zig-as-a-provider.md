# 274. Zig as a provider

Date: 2026-12-06

## Status

Accepted

Amends [108. Host and cross compilers](0108-host-and-cross-compilers.md)

## Context

D108 took `zig cc` for the C libraries of every target in one download; with cross `gcc` (D273),
`clang` with sysroots and toolchain packs of Linux sysroots, llvm-mingw and wasi-sdk, every target
but one keeps a cross toolchain made of real C compilers, and CΔ depends on one foreign tool fewer.

## Decision

Zig is not a provider of CΔ. The `zig` provider is removed only once every tier 1 target builds and
passes without it, so no target stops working on the way.

## Consequences

The one lost is `aarch64-macos-none` from another host, since the SDK of its system cannot be
redistributed: it builds on macOS.
