# 231. Byte order mark in ReadAllText

Date: 2026-12-04

## Status

Accepted

## Context

.NET programs expect the mark gone, and a string that starts after it could not be freed as returned
(D220); reading the first bytes before allocating keeps both, with no copy.

## Decision

`ReadAllText` drops a leading UTF-8 mark without allocating it.

## Consequences

Not recorded.
