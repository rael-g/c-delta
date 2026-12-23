# 335. Location of CΔ components of the compiler

Date: 2026-12-23

## Status

Accepted

## Context

Not recorded.

## Decision

A CΔ component of the compiler lives in `src/native/` and is built by the `cdc` of the same commit.
The CΔ version of a component is the project `src/native/<Project>/<Project>.csproj` over
`CDelta.Sdk`, with the same name as the C# project it replaces, and `src/native/CDelta.Stages` is
`cdelta-stages`. They are not in `CDelta.slnx`: `eng/native.sh` builds them with the `cdc` and the
SDK just built from the tree, the way samples build, and `eng/check.sh` and `eng/ci.sh` run it. When
the port ends the C# projects are gone and the native ones move up to `src/`.

## Consequences

Not recorded.
