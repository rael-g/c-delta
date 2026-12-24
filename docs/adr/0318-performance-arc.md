# 318. Performance arc

Date: 2026-12-17

## Status

Accepted

Amended by [323. Cost of the pre-push check](0323-cost-of-the-pre-push-check.md)

Amends [158. Build speed](0158-build-speed.md)

Amends [187. Scope of M6 to M10](0187-scope-of-m6-to-m10.md)

Amended by [343. The std against its references](0343-the-std-against-its-references.md)

## Context

The arc of build speed covered only how fast `cdc` compiles, while users and contributors also wait
on the compiler's own build, the editor, the tests and CI, and pay for the size and speed of what
`cdc` produces.

## Decision

Performance is one arc over every front, measured before it is optimized. One arc measures all of
them with one harness and one history, gives each measure a budget that CI enforces, adds stress
programs that run each limit until it breaks, and only then optimizes, so a change that makes one
front faster cannot silently make another slower.

## Consequences

Not recorded.
