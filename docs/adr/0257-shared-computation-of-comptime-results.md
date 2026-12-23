# 257. Shared computation of comptime results

Date: 2026-12-05

## Status

Accepted

## Context

Not recorded.

## Decision

Builds that miss the same comptime result compute it once. The six builds of the case mapping case
started together and each computed the tables, so a lock beside the entry makes the others wait for
the first and read its result.

## Consequences

Not recorded.
