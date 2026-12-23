# 195. Running cdc with Exec

Date: 2026-12-03

## Status

Accepted

Amends [116. Port of the compiler to CΔ](0116-port-of-the-compiler-to-c.md)

## Context

`cdc` reads the project itself and prints diagnostics in the canonical format `Exec` already
reports, so a task assembly adds an MSBuild package pinned to one SDK, a `netstandard2.0` assembly
loaded into every MSBuild and IDE process, and nothing a build needs.

## Decision

The SDK runs `cdc` with `Exec`, and `CDelta.Build.Tasks` is removed from the host projects of D116.

## Consequences

Not recorded.
