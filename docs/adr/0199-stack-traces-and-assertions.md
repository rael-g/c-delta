# 199. Stack traces and assertions

Date: 2026-12-04

## Status

Accepted

Amends [189. Tests and assertions](0189-tests-and-assertions.md)

## Context

A stack trace needs two things that platforms give unevenly: walking the frames and reading debug
information.

## Decision

Panics capture stack frames portably and the host resolves them, and assertions return errors.
Walking needs only frame pointers, which every target can keep in safe modes at a small cost, so the
program captures return addresses itself, on consoles and bare metal too; reading debug information
is left to the host, where `cdc` already runs the program or is given its report, so no target
carries a symbolizer. Assertions follow errors, not panics: they write the failure and return
`AssertError.Failed`, so a failing test runs its `Defer` and its leak check, the error return trace
names its line in every safe build, and tests that share one process survive a failed assertion.

## Consequences

`[StackTraceHidden]`, the .NET name, then moves a helper's panic to its caller without a hidden
argument.
