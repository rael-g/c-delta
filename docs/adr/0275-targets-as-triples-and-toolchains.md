# 275. Targets as triples and toolchains

Date: 2026-12-06

## Status

Accepted

Supersedes [124. Target data table](0124-target-data-table.md)

## Context

The table of targets in the compiler held, per triple, the sizes and rules its layouts need, so a
triple outside it was refused.

## Decision

A target is a triple and a toolchain, and its facts come from the toolchain. Those facts are what a
C compiler already declares: `-dM -E` gives the size of a pointer and of `long`, the type of
`wchar_t`, the signedness of `char` and the presence of `__int128` and `_Float16`, and a probe
compiled for the target and read back gives the rest, with nothing run on the target. Any triple
whose architecture the compiler knows is accepted, with its facts read once from its toolchain and
cached; its system selects the platform layer of the std, and a system with none is `freestanding`.
The toolchain comes from a provider, from project properties that name the compiler, its dialect
(`gcc`, `clang` or `msvc`), a sysroot and flags, or from a CMake toolchain file, which CMake itself
evaluates, so the toolchains the ecosystem already ships, those of console SDKs included, serve CΔ
unchanged.

## Consequences

The listed targets become the targets tested per tier, and the old table the facts their probes must
give.
