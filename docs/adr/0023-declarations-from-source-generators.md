# 23. Declarations from source generators

Date: 2026-11-24

## Status

Superseded by [245. Native cdc and compilation hooks](0245-native-cdc-and-compilation-hooks.md)

## Context

Roslyn must see every declaration before comptime runs. A tool outside the compiler sees no semantic
model and no IDE; an incremental generator sees both and already runs in the IDE, because a CΔ
project is a C# project.

## Decision

Comptime does not create types or declarations; Roslyn source generators do. `cdc` runs a project's
generators as the IDE does, and their output is CΔ checked like any other source. A generator writes
declarations and comptime computes what can be computed from `TypeInfo`.

## Consequences

The repository and the SDK use them where a name must exist: `CDelta.Diagnostics` from the registry
of `diagnostics.md`, so the normative table is the only place a code is added; typed fields for
build options, so their names are checked by C#; and later, a member per asset file.
