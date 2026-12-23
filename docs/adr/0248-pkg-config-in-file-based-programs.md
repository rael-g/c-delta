# 248. pkg-config in file-based programs

Date: 2026-12-04

## Status

Accepted

## Context

A directive carries no metadata, and probing `pkg-config` for every `NativeLibrary` would make the
link depend on what the machine has installed.

## Decision

A file-based program reaches `pkg-config` through the list property `NativePkgConfig`.

## Consequences

Not recorded.
