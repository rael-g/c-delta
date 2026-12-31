# 158. Build speed

Date: 2026-11-25

## Status

Accepted

Amended by [245. Native cdc and compilation hooks](0245-native-cdc-and-compilation-hooks.md)

## Context

Not recorded.

## Decision

Build speed is a requirement, measured in CI. A warm compiler server, the generated C split by
module with cached objects, and a NativeAOT `cdc` remove most of the latency of a rebuild. A build
language of CΔ's own is not a candidate.

## Consequences

Not recorded.
