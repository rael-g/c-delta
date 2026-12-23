# 254. Conformance modes before a push

Date: 2026-12-05

## Status

Accepted

Amends [227. Commit and push checks](0227-commit-and-push-checks.md)

Amended by [323. Cost of the pre-push check](0323-cost-of-the-pre-push-check.md)

## Context

The level took 404 s against 3 minutes: one case recomputed the Unicode tables in each of its 13
runs, the strict C check built every case a second time, one end to end case chained 25 commands,
and conformance and end to end ran one after the other.

## Decision

The pre-push level runs conformance in two modes, and no case pays twice for the same work. `Debug`
and `ReleaseFast` hold the checks and the optimizer, so `ReleaseSafe` and `ReleaseSmall` move to the
hosted level, by the rule that what grows moves to a later level.

## Consequences

Not recorded.
