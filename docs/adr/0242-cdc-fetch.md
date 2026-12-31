# 242. cdc fetch

Date: 2026-12-04

## Status

Accepted

Superseded by [377. cdc fetch is removed](0377-cdc-fetch-is-removed.md)

## Context

Fetching needs a command of its own so that a build can run offline afterwards and CI can fetch
once; `cdc build` fetches too, so a build without MSBuild needs no extra step.

## Decision

`cdc fetch` downloads the source references, and the SDK target runs it.

## Consequences

Not recorded.
