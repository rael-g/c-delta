# 259. VS Code extension

Date: 2026-12-05

## Status

Accepted

Amended by [312. Editor protocols for running, testing and debugging](0312-editor-protocols-for-running-testing-and-debugging.md)

## Context

VS Code runs extensions only as JavaScript, but `cdc lsp` publishes nothing but diagnostics, so
speaking the protocol takes a few messages and needs neither a client library nor Node packages in
the repository.

## Decision

The VS Code extension is JavaScript with no package dependency. It is not published in M7, and the
editor part of the acceptance is checked by hand.

## Consequences

Not recorded.
