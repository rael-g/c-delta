# 266. CI runners per host

Date: 2026-12-05

## Status

Accepted

## Context

Wine and emulators execute the programs built for a target from the Linux host, which validates the
generated code but never runs `cdc`, the SDK or the processes they start on Windows or macOS. A
macOS virtual machine outside Apple hardware is not an option under Apple's license, and a local
Windows machine is only for debugging what the runner reports.

## Decision

`cdc` is validated on each host it runs on by a CI runner of that OS. Each host gets a runner that
builds the compiler and runs the conformance suite, the std's tests and the `sdk` end to end case
for its native target, on every change and on demand.

## Consequences

Not recorded.
