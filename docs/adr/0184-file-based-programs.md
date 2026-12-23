# 184. File-based programs

Date: 2026-11-26

## Status

Accepted

## Context

Not recorded.

## Decision

A single file is a file-based program. The directives C# 14 parses in file-based programs give it
properties, packages and references, the properties `CSource`, `CIncludeDir`, `CDefine` and
`NativeLibrary` its C, and `#!/usr/bin/env cdc` makes it a script.

## Consequences

Through `#:sdk CDelta.Sdk` the same file opens in the IDE and runs under `dotnet run`, with no
syntax of CΔ's own, and `cdc` caches its output, so a script that did not change runs at once.
