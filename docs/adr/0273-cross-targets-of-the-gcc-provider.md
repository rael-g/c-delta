# 273. Cross targets of the gcc provider

Date: 2026-12-06

## Status

Accepted

Amends [108. Host and cross compilers](0108-host-and-cross-compilers.md)

## Context

Not recorded.

## Decision

The `gcc` provider builds for other targets than the host. A cross `gcc` is found by
`CDELTA_GCC_<TARGET>`, then `<triple>-gcc` on `PATH`, after `clang` with a sysroot in the `auto`
order of a foreign target.

## Consequences

The cross compilers of distributions and the GCC based toolchains of vendors, embedded boards and
homebrew consoles then build CΔ as they are, and a toolchain pack built on GCC, such as the Arm GNU
toolchain, is one case of it.
