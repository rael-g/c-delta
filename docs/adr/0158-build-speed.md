# 158. Build speed

Date: 2026-11-25

## Status

Accepted

Amended by [245. Native cdc and compilation hooks](0245-native-cdc-and-compilation-hooks.md)

Amended by [318. Performance arc](0318-performance-arc.md)

## Context

Not recorded.

## Decision

Build speed is a requirement, measured in CI. A warm compiler server, the generated C split by
module with cached objects, and a NativeAOT `cdc` remove most of the latency of a rebuild. If the
spike shows that MSBuild is what keeps the .NET SDK required, a reader for the subset of the project
file that [language/modules-build.md](../language/modules-build.md) defines, falling back to MSBuild
for anything else, is a candidate; a build language of CΔ's own is not.

## Consequences

Not recorded.
