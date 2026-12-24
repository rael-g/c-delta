# 245. Native cdc and compilation hooks

Date: 2026-12-04

## Status

Accepted

Supersedes [23. Declarations from source generators](0023-declarations-from-source-generators.md)

Supersedes [116. Port of the compiler to CΔ](0116-port-of-the-compiler-to-c.md)

Amends [158. Build speed](0158-build-speed.md)

Amended by [251. NativeAOT publication of cdelta-roslyn](0251-nativeaot-publication-of-cdelta-roslyn.md)

Supersedes [111. One analyzer for the IDE and cdc](0111-one-analyzer-for-the-ide-and-cdc.md)

Supersedes [117. IR as the host boundary](0117-ir-as-the-host-boundary.md)

Amends [112. cdc out of process](0112-cdc-out-of-process.md)

Amended by [345. The C API, evaluation, fetch, archives and bootstrap of M10](0345-the-c-api-evaluation-fetch-archives-and-bootstrap-of-m10.md)

## Context

CΔ is C with the face of C#, so its compiler is a CΔ program and every extension of the compiler is
CΔ code: nothing that compiles CΔ runs on .NET.

## Decision

`cdc` is a native CΔ program, Roslyn is a native library, and compilation hooks replace generators
and analyzers. Roslyn is reached through `cdelta-roslyn`, the C# frontend and the subset checker
published with NativeAOT as a self-contained library whose C API keeps a session per project, so an
editor rebinds only what changed; it loads no assembly. If NativeAOT cannot compile Roslyn, the same
library ships as self-contained .NET hosted by `cdc` through the .NET hosting API, behind the same C
API, and nothing outside the library changes; a spike decides this before any other work of this
decision. `cdc` reads the subset of the project file and resolves CΔ packages from their feeds
itself, so the `cdc` that is distributed runs without .NET installed, while building `cdc` from
source still needs the .NET SDK for `cdelta-roslyn`. MSBuild and the C# language service stay as
faces: `dotnet build` runs `cdc`, and completion and navigation come from the C# language server.
What a generator wrote and what an analyzer checked come from a method marked `[CompilationHook]`,
run by the comptime interpreter over a read-only view of the package: one given a `SourceOutput`
writes CΔ source before a second binding, one given only a `DiagnosticOutput` checks the final
program, and a hook may live in the package it serves when it binds without generated code. The use
of an API is checked at its call by comptime, the rules of CΔ belong to the compiler, and a Roslyn
diagnostic that CΔ decides otherwise is turned off by the SDK's configuration and decided by a rule
of the compiler, never by a suppressor. `cdc lsp` gives editors the diagnostics the C# language
server cannot know, beside it, and writes the hooks' sources again as files change. This replaces
D023 and D116 and turns the NativeAOT spike of D158 into the spike above; the hooks and `cdc lsp`
come in M7, over the interpreter of today, and `cdelta-roslyn` with the native `cdc` in M10.

## Consequences

Not recorded.
