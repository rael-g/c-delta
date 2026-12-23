# 190. Order of closing gaps

Date: 2026-11-27

## Status

Accepted

Amends [185. Sources of C code](0185-sources-of-c-code.md)

## Context

Not recorded.

## Decision

Gaps close by projection first, then by the std or an official package. Three levels answer what C#
programmers reach for, each with its parity document: the std for the BCL, the official packages
`CDelta.<area>` for the packages outside it, from Microsoft or the community, and the projections
`CDelta.Native.<library>` for the bindings of native libraries. The package name is the root of its
namespace. Official packages live in an official monorepo with the dependency providers, in place of
the community monorepo of D185; projections live in the community monorepo of D164 and depend only
on the std, while an official package may build on a projection.

## Consequences

Since a projection of a C library that does the job takes no design, it fills a gap of the std or of
the official packages partially at once, and the parity row says so until the std or the package
answers it, often over the same projection.
