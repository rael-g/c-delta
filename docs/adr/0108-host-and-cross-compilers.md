# 108. Host and cross compilers

Date: 2026-11-24

## Status

Accepted

Amended by [274. Zig as a provider](0274-zig-as-a-provider.md)

Amended by [273. Cross targets of the gcc provider](0273-cross-targets-of-the-gcc-provider.md)

## Context

Not recorded.

## Decision

The platform's C compiler builds for the host; `zig cc` is the provider of cross compilation,
because it carries the C libraries of every target in one download. `Debug` builds of the host on
`x86_64` Linux compile with tcc, first in `auto`: compiling the generated C is the largest share of
a rebuild, tcc does it an order of magnitude faster, and it optimizes nothing, so `ReleaseSafe`
keeps the optimizing compilers.

## Consequences

A user who never cross-compiles never needs Zig, and only one provider knows about it, so it can be
replaced by clang with sysroots or by toolchain packs.
