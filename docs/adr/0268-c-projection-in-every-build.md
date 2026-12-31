# 268. CΔ projection in every build

Date: 2026-12-06

## Status

Accepted

## Context

Committed generated output needs drift, reconstruction and coverage checks to be trusted, and still
meets stale files and hand edits.

## Decision

The CΔ projection is made in every build, from annotations, by compiler code. An import with
`Project` is projected in the build as its stubs are, so it never drifts; a library's annotation
package commits only the surface of its projection, which `cdc project --check` compares, so a
corrected fact is reviewed as a diff. The projection generates declarations, since comptime creates
none, with bodies over generic helpers of the std; it is compiler code, so the interpreter is not on
its path.

## Consequences

Not recorded.
