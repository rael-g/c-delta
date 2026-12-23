# 240. CΔ NuGet packages

Date: 2026-12-04

## Status

Accepted

## Context

A `package.props` would describe the package a second time, in a format of its own that drifts from
the project file; the project file already holds everything, including conditions on the target.

## Decision

A CΔ NuGet package carries its project directory, and a consumer builds it as a `ProjectReference`.

## Consequences

Not recorded.
