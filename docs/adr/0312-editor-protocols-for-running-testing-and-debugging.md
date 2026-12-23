# 312. Editor protocols for running, testing and debugging

Date: 2026-12-16

## Status

Accepted

Amends [259. VS Code extension](0259-vs-code-extension.md)

## Context

The editor support of CΔ was a VS Code extension that only showed diagnostics; running, testing and
debugging needed a hand-written launch configuration or the command line, and an editor other than
VS Code had nothing.

## Decision

Running, testing and debugging reach every editor through open protocols. Each feature goes through
a protocol any editor speaks, and the VS Code extension is a thin client of them. `cdc lsp` puts
code lenses over `Main` and over each test, to run, test or debug it, and answers
`workspace/executeCommand` for them. `cdc dap` is a Debug Adapter Protocol server: it builds in
Debug, starts the native debugger's own adapter, `lldb-dap` or `gdb -i dap`, with the generated
formatters loaded, and relays the session, so an editor configures one command for every target. For
VS Code the support is two extensions, as for C#: `cdelta` is the language, its grammar and the
client of `cdc lsp`, and needs nothing else; `cdelta-devkit` depends on it and adds running, the
test view fed by `cdc test --list` and the events of `cdc test --json`, and the debug configuration
of `cdc dap`. Both are published to the Open VSX registry as well as to the VS Code Marketplace, so
editors built on VS Code that use Open VSX install the same extensions.

## Consequences

Not recorded.
