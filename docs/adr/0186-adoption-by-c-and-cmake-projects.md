# 186. Adoption by C and CMake projects

Date: 2026-11-27

## Status

Accepted

## Context

Not recorded.

## Decision

A C project moves to `cdc` unchanged, and a CMake project adopts CΔ without moving. A package may be
C alone, with its entry point at the C `main` and its public headers as `CHeader` items, and its C
sources see the export header, so CΔ replaces its C a file at a time. A CMake project builds a CΔ
package through `cdelta_add_library` of the CMake package shipped with `cdc`, so adoption never
starts by replacing the build system.

## Consequences

Not recorded.
