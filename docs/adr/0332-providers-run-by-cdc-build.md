# 332. Providers run by cdc build

Date: 2026-12-22

## Status

Accepted

Amends [313. Engine adoption before self-hosting](0313-engine-adoption-before-self-hosting.md)

## Context

D313 is done when an engine builds through `cdc` with no file written by hand, but a provider is a
set of MSBuild targets, so `cdc build` of a project with a `CMakeLibrary`, a `VcpkgPackage` or a
host tool failed until a `dotnet build` had run once for that target.

## Decision

`cdc build` runs the providers itself. Providers stay MSBuild targets, written once and run the same
in the IDE: when the project, or a package it references, has targets of its own, `cdc build`,
`run`, `test` and `publish` run the SDK's target `CDeltaPrepare` through `dotnet msbuild`, once per
project and target, before they read the recipes, and that target runs `CDeltaHostTools` and every
provider. A project with no targets keeps the path with no MSBuild. The several projects of one
command (D313) prepare in dependency order, each with the target and mode of the build.

## Consequences

Not recorded.
