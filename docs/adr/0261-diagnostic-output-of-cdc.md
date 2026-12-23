# 261. Diagnostic output of cdc

Date: 2026-12-05

## Status

Accepted

## Context

That line is what MSBuild, the CI, scripts and agents already parse, and the language server is the
protocol every editor speaks, so a JSON or SARIF output would be a third format for no new reader.

## Decision

`cdc` prints diagnostics only as lines in the format of MSBuild, and editors read them from `cdc
lsp`. The format now also covers diagnostics with no source location, the warnings of Roslyn and of
hooks, the messages of the C compiler and the linker, the stream, the order and color.

## Consequences

Not recorded.
