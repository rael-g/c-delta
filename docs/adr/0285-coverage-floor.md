# 285. Coverage floor

Date: 2026-12-07

## Status

Accepted

Amends [271. Generated reference and measured coverage](0271-generated-reference-and-measured-coverage.md)

## Context

Not recorded.

## Decision

Coverage has a floor that only rises, and targets for M11. Every part the report of
`eng/coverage.sh` totals, the compiler and each package of CΔ code, has a floor in
`eng/coverage-floor.txt`, set to its figure when the floor is introduced; the script fails when a
part falls below its floor, and raises the floor when a part rises, so coverage never goes down. The
targets are 90% of lines for the std and the corelib, the code every program carries, and 80% for
the compiler, whose correctness rests as much on the conformance suite and the differential test;
M11 is accepted with them met. Fuzzing, with comptime as its oracle, joins the arc Testing. This
replaces the "not gated" of D271.

## Consequences

Not recorded.
