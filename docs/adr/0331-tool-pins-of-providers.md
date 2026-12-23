# 331. Tool pins of providers

Date: 2026-12-22

## Status

Accepted

Amends [313. Engine adoption before self-hosting](0313-engine-adoption-before-self-hosting.md)

Amends [330. Private definitions of CMake libraries](0330-private-definitions-of-cmake-libraries.md)

## Context

D313 has each provider fetch its own tool by hash, and `CDelta.Vcpkg` (vcpkg pinned, its registry by
URL and commit) shares the pin of `CDelta.CMake` for CMake.

## Decision

A provider pins every tool the result depends on. Ninja decides nothing CMake does not, yet a build
from Makefiles differs in order and speed by machine, so `CDelta.CMake` pins Ninja the same way and
no longer falls back to Makefiles. `git` is only a transport whose result is checked by its commit,
and `pkg-config` is already the system's for `NativeLibrary` items, so both come from `PATH`. The
dependencies are given by a `vcpkg.json` or by `VcpkgPackage` items, never both: with a manifest,
items only set `Linkage`, which applies to that port alone, and `CDeltaVcpkgLinkage` to all. To
learn which definitions of a CMake target are public (D330), the provider adds a script through
`CMAKE_PROJECT_INCLUDE`; a value the library's `Options` give to that variable is included by the
script first, so neither is lost. `cdc --target` sets `CDeltaTarget` on every project it evaluates,
dependencies included, so a provider and `cimport` see the target of the build.

## Consequences

Not recorded.
