# 270. Defaults removed by the manifest

Date: 2026-12-06

## Status

Accepted

## Context

Not recorded.

## Decision

What a projection cannot show, the manifest removes by its default. A parameter with `ann.default`
whose type has no projection leaves the projected signature and the call passes the default, so
`sqlite3_exec`'s error message and `vkCreateInstance`'s allocator are dropped by one manifest line
each, written by the package that chose to drop them, instead of refusing the whole function.
Callback parameters are annotated by extending the parameter's key with the callback's parameter, so
a callback is projected by the same table as a function.

## Consequences

Not recorded.
