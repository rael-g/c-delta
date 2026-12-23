# 180. Layout and versioning of CΔ libraries

Date: 2026-11-26

## Status

Accepted

## Context

Not recorded.

## Decision

A CΔ library is laid out and versioned as an installed C library. Its output is a prefix
(`include/`, `lib/`, `bin/`, `lib/cmake/`, `lib/pkgconfig/`), so `find_package` and `pkg-config`
find it with no configuration, and it is versioned by the property `Version` as C libraries are: a
shared library carries the major version in its soname, so a consumer never loads an incompatible
one. The export header names nothing of CΔ's own: an exported struct or enum carries its C name in
the IR as an exported function does, the guard is derived from the package name, and function
pointer types are spelled in full instead of through generated typedefs, whose names would change
with unrelated edits.

## Consequences

Not recorded.
