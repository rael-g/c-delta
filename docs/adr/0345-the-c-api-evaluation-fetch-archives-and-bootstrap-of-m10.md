# 345. The C API, evaluation, fetch, archives and bootstrap of M10

Date: 2026-12-24

## Status

Accepted

Amends [222. Building cdc from source](0222-building-cdc-from-source.md)

Amends [245. Native cdc and compilation hooks](0245-native-cdc-and-compilation-hooks.md)

Amends [320. One output directory for a project](0320-one-output-directory-for-a-project.md)

## Context

The review of the M10 design left the later bullets open. The C API of `cdelta-roslyn` returned a
whole package as text while the core asks for bodies on demand, lacked most of what the core asks
for, and read the project itself although `cdc` is the one that reads it; the binary IR had no
format. `evaluation.json` had no schema, and `cdc fetch` no stated subset of NuGet. The archive
left out the editor and libclang, named no files and promised an install script. The bootstrap
had no answer for the first native release, which has no previous bootstrap C, nor for the hosts
the release workflow runs on.

## Decision

`cdc` alone reads the project and opens a `cdelta-roslyn` session with its evaluation; one
request call answers every member of the core's body provider and the session operations, in
messages of a binary IR format of versioned, little-endian tables. `evaluation.json` has a schema
of format `1`, which `cdc` also builds when it reads a project itself. `cdc fetch` reads v3 feeds
from `nuget.config` without credentials, exact and minimum versions with NuGet's lowest applicable
and nearest wins rules, no lock file, and NuGet's global packages folder. The archive is
`cdc-<version>-<host triple>` with `bin/` and `lib/`, the editor and libclang included, and no
install script; a project that imports targets builds through MSBuild. The first native release is
built by the C# `cdc` of the same commit; releases run on the three hosts; the `CDelta.Cli` tool is
deprecated when M10 ends. The C# that stays is the code inside the two NativeAOT programs.

## Consequences

The core keeps its lazy lowering across the library boundary, and the API grows by request kinds,
not functions. A user without .NET builds projects within the documented subset of items and
NuGet; anything beyond it needs `dotnet build`, which is said with a diagnostic, never guessed.
