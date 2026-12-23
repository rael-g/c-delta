# 283. Testing.TempDir in the first version

Date: 2026-12-07

## Status

Accepted

Amends [187. Scope of M6 to M10](0187-scope-of-m6-to-m10.md)

Amends [189. Tests and assertions](0189-tests-and-assertions.md)

## Context

The std's own tests need a directory to create files in on every host, and a path written into a
test is POSIX only, so `TempDir` leaves the BCL parity arc and joins the first version;
`Testing.Executable` stays there.

## Decision

`Testing.TempDir` is in the first version.

## Consequences

Not recorded.
