# 164. Dependencies from NuGet or a hashed URL

Date: 2026-11-26

## Status

Accepted

Amended by [185. Sources of C code](0185-sources-of-c-code.md)

## Context

Not recorded.

## Decision

Dependencies come from NuGet or from a URL with a hash. NuGet carries published CΔ packages with
versions, a package type and lock files; `CDeltaFetch` carries anything else, as `zig fetch` and
CMake's `FetchContent` do: an archive or a git commit fixed by its hash, built as a CΔ package or by
a recipe for C. A package may also carry an annotation manifest (D170) with the facts of a C
library, beside a `CDeltaFetch` recipe that builds it or alone, for a library of the system; one
publication then makes the library idiomatic in every projection. The packages of common libraries
come from one community monorepo, where anyone corrects a fact by a pull request and the repository
publishes each package to NuGet, so facts outlive the author who wrote them.

## Consequences

A C library becomes a one-line dependency without being republished.
