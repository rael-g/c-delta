# 238. C library of the deps case

Date: 2026-12-04

## Status

Accepted

## Context

Committing a release of zlib would bring third-party work into the repository and downloading it
would need the network; a small library of the case exercises the same `SourceReference`, archive
and hash, and the system's zlib exercises `PkgConfig`.

## Decision

The `deps` end to end case packs a C library of its own, and takes zlib from the system.

## Consequences

Not recorded.
