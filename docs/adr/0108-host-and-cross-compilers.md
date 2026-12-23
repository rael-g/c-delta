# 108. Host and cross compilers

Date: 2026-11-24

## Status

Accepted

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
