# 369. The C# diagnostics stay with the host frontends

Date: 2026-12-27

## Status

Accepted

## Context

`Diagnostics` is a portable project, so it becomes CΔ in M10 and its source generator was to be
deleted when it did. But `Frontend.CSharp` and `Frontend.CSharp.Rules` stay C# permanently inside
`cdelta-roslyn`, and they report diagnostics of the registry, so they need a C# registry for as long
as they exist. A compilation hook cannot generate it for them, since building `cdc` would then need
`cdc`.

## Decision

- `CDelta.Diagnostics` and `CDelta.Diagnostics.Generator` stay C#, built into `cdelta-roslyn` with
  the host frontends; the C# `Diagnostics` is no longer a portable project that is deleted.
- The native `CDelta.Diagnostics` generates its registry with the compilation hook
  `CDelta.Diagnostics.RegistryHook.Generate` from the same table, read as its `CDeltaInput`. Both
  read the table by the same rules, and a missing heading, an empty table, or a malformed or
  duplicated row fails the build in both; the hook reports it as `REG001`.
- CI compares the two registries code for code and message for message.

## Consequences

The table stays the single source. The C# left after M10 includes the C# `Diagnostics` the host
frontends use.
