# 288. docir over the IR

Date: 2026-12-07

## Status

Accepted

## Context

The IR already carries every doc comment as `cdelta.Doc`, from C# and from C headers alike, so one
reader covers every frontend of `cdc` and the projections, and a name in a comment is resolved by
the declaration's key instead of by its spelling.

## Decision

docir reads the IR of CΔ. docir, the documentation compiler of the reference, gets its core and
writers rewritten as a package of CΔ code and a reader of the IR, behind `cdc doc read`, `link`,
`write` and `query`. For it the IR records the dialect of each comment and the source signature of
each declaration, and the C the backend writes carries the doc comments of what it defines. The
command line of docir keeps its own readers for projects that are not CΔ. It is built in the arc
Tooling, after M10.

## Consequences

Not recorded.
