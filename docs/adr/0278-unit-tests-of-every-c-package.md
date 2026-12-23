# 278. Unit tests of every CΔ package

Date: 2026-12-06

## Status

Accepted

## Context

The std was tested only through conformance cases, which check the language and the compiler and
reach the std by accident.

## Decision

Every package of CΔ code has unit tests of its own, and coverage counts them. Each package of CΔ
code in the repository gets `[Test]` methods beside its code, with substitutes for the contracts it
depends on, run by `cdc test` in the CI level; its coverage comes from those runs under `kcov`,
which `cdc test --runner` makes possible on the host, and the report shows each module, so the least
tested area stands out before any floor is set.

## Consequences

Not recorded.
