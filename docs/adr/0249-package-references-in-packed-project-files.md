# 249. Package references in packed project files

Date: 2026-12-04

## Status

Accepted

## Context

The package's project file stays the one description of its references, and the consumer needs no
rule for a reference whose path is missing.

## Decision

Packing turns a `ProjectReference` into a `PackageReference` in the copied project file.

## Consequences

Not recorded.
