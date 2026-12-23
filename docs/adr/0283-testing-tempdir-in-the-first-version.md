# 283. Testing.TempDir in the first version

Date: 2026-12-07

## Status

Accepted

## Context

The std's own tests need a directory to create files in on every host, and a path written into a
test is POSIX only, so `TempDir` leaves the BCL parity arc and joins the first version;
`Testing.Executable` stays there.

## Decision

`Testing.TempDir` is in the first version.

## Consequences

Not recorded.
