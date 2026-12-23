# 313. Engine adoption before self-hosting

Date: 2026-12-16

## Status

Accepted

Amended by [331. Tool pins of providers](0331-tool-pins-of-providers.md)

Amended by [332. Providers run by cdc build](0332-providers-run-by-cdc-build.md)

Amends [187. Scope of M6 to M10](0187-scope-of-m6-to-m10.md)

## Context

KernelEngine already uses CΔ, but its build orchestrates the rest outside it: for each target it
fetches vcpkg, writes CMake toolchain files and vcpkg triplets by hand for `zig cc`, separates the
host's triplet from the target's, fetches prebuilt libraries and host tools per platform, builds its
plugins into a shared prefix, copies assets next to the programs, and only then calls `cdc`. Until
CΔ orchestrates that itself, the engine cannot move more of itself to it, and the arcs after M11
that would do it come too late, after M10 rewrites the compiler.

## Decision

What an engine needs to adopt CΔ comes before self-hosting. Into M9 move: `CDelta.Composition`; the
dependency providers with `CDelta.Vcpkg` and `CDelta.CMake`, which fetch their own tool fixed by
hash; a CMake toolchain file written by `cdc` for any target, from which a provider derives a vcpkg
triplet; dependencies for the host beside those for the target, for tools that run during the build;
prebuilt libraries chosen by target; content files copied to the output, a dependency's included;
the `Dynamic` linkage and several outputs sharing one prefix; several projects in one build; and C
projects with `cdc cmake`. Each is designed in the build documents before it is built.

## Consequences

Not recorded.
