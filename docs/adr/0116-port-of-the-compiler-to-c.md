# 116. Port of the compiler to CΔ

Date: 2026-11-25

## Status

Amended by [195. Running cdc with Exec](0195-running-cdc-with-exec.md)

Superseded by [245. Native cdc and compilation hooks](0245-native-cdc-and-compilation-hooks.md)

## Context

Writing the compiler in the CΔ subset from the start is rejected: `Try`, `Defer` and spans as fields
cannot run on .NET, and the subset still changes before M7.

## Decision

The compiler is ported to CΔ, except a .NET host. The host keeps what needs Roslyn or MSBuild:
`Frontend.CSharp`, `Frontend.CSharp.Rules` and `Build.Tasks`. Every other project is written in C#
until M7 and then ported to CΔ one component at a time.

## Consequences

Not recorded.
