# 330. Private definitions of CMake libraries

Date: 2026-12-19

## Status

Accepted

Amended by [331. Tool pins of providers](0331-tool-pins-of-providers.md)

## Context

The `CMakeLibrary` provider (D313) turns the targets CMake reports into a recipe, and CMake tells
apart what a target uses for itself from what it gives to those that link it.

## Decision

A CMake library keeps what it keeps private. A `PUBLIC` or `INTERFACE` compile definition or include
directory becomes a `CDefine` or `CIncludeDir` item, which reaches dependents by the resolution
rules; a `PRIVATE` one becomes `Flags` of that target's `CSource` items, so a macro the library
defines for its own sources never changes how a dependent reads its headers. The provider reads the
wanted targets and those they depend on, takes static, object and interface libraries and refuses
other kinds with `CD0001`, writes one recipe per target under `obj/cdelta/cmake/`, reconfigures only
when a `CMakeLists.txt`, a `.cmake` file or the `Options` change, prefers Ninja to Makefiles, and is
overridden by `CDeltaCMakeUrl` with `CDeltaCMakeSha256` together.

## Consequences

Not recorded.
