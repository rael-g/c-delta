# 310. Language server for files outside a project

Date: 2026-12-16

## Status

Accepted

## Context

`cdc build` and `cdc run` take a single `.cs` file, but `cdc lsp` published nothing for it, so a
one-file program opened in the editor showed no error.

## Decision

The language server checks a file outside every project as `cdc build` does. A `.cs` file with no
project file in its directory or above is checked as the one-file program `cdc build <file>` would
build, directives included. For such a file `cdc lsp` publishes every error of the build, those of
C# included, since the C# language server binds a file with no project against the .NET libraries
and knows nothing of `Std` or the corelib.

## Consequences

Not recorded.
