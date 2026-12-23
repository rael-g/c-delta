# 185. Sources of C code

Date: 2026-11-27

## Status

Accepted

Amends [164. Dependencies from NuGet or a hashed URL](0164-dependencies-from-nuget-or-a-hashed-url.md)

Amended by [190. Order of closing gaps](0190-order-of-closing-gaps.md)

## Context

Not recorded.

## Decision

C code comes from three places, linked as the reference nearest the root says. The package's own C
items, the sources of a dependency, or a library compiled elsewhere. A `SourceReference` replaces
the `CDeltaFetch` of D164: sources at a URL fixed by their hash, or vendored at a `Path`, built as a
CΔ package or by a recipe; no build system of the library runs, and the headers it would generate
come from its own templates through `CConfigHeader`. Package managers and build systems of C enter
as dependency providers, packages of MSBuild targets from the community monorepo that add an
installed prefix or write a recipe, as a provider for CMake does from CMake's file API; the SDK
knows none of them, and a library with a `CMakeLists.txt` needs no hand-written recipe. `Linkage`,
`Static`, `Dynamic` or `System`, is chosen by the reference nearest the root, as NuGet chooses
versions, and everything else is a fixed rule: include directories and defines reach dependents,
flags stay private, a static `pkg-config` library brings its private libraries, and a shared library
found outside the system's directories travels next to the output. A shared library carries only C,
since CΔ code is always compiled into the output (D162). Nobody writes a hash: `cdc add` writes any
dependency, `cdc deps` shows which reference decided each, and `cdc recipe` drafts a recipe from the
content.

## Consequences

Not recorded.
