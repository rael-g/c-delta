# 109. The project file

Date: 2026-11-24

## Status

Accepted

## Context

IDEs open it, NuGet distributes packages, MSBuild orders builds.

## Decision

The project file is an MSBuild SDK-style `.csproj` using `CDelta.Sdk`. The target is the property
`CDeltaTarget`: MSBuild reserves `Target`, the names .NET already uses (`RuntimeIdentifier`,
`PlatformTarget`) carry other meanings, and the `CDelta` prefix, as in `CDeltaEdition`, marks a
property no other SDK defines.

## Consequences

Not recorded.
