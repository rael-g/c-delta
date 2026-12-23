# 323. Cost of the pre-push check

Date: 2026-12-18

## Status

Accepted

Amends [318. Performance arc](0318-performance-arc.md)

Amended by [326. Dependency checks by content](0326-dependency-checks-by-content.md)

Amends [254. Conformance modes before a push](0254-conformance-modes-before-a-push.md)

## Context

The CI level had a budget of three minutes and took eleven: about four hundred conformance cases
built in two modes on the host and on the foreign targets each lists, every case compiled again the
C of the std it uses, and the hook ran all of it for a push that changed only documentation.

## Decision

The check before a push costs what the change needs. A push whose changes since the tree last tested
are all under `docs/` runs the checks of the documentation, `eng/docs.sh` and `eng/design.sh`, and
records the tree. Foreign targets leave the CI level for the hosted level, which runs on every push
and pull request. The object cache of D318 comes before the rest of that arc: an object is kept by
the SHA-256 of its C, its flags and the compiler, in the user's cache bounded by D319, so the C of
the std that every case shares is compiled once for each mode and target. Each level prints the time
of each phase beside its slowest cases.

## Consequences

Not recorded.
