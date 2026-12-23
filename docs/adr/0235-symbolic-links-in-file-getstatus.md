# 235. Symbolic links in File.GetStatus

Date: 2026-12-04

## Status

Accepted

## Context

A status that describes something other than what `Open` would open misleads, and the one walk that
must not follow links, a recursive delete, already sees a link as the kind of its directory entry.

## Decision

`File.GetStatus(path)` follows symbolic links, as opening the path does.

## Consequences

Not recorded.
