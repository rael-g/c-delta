# 268. CΔ projection in every build

Date: 2026-12-06

## Status

Accepted

## Context

kabic committed its generated output and needed drift, reconstruction and coverage checks to trust
it, and still met stale files and hand edits.

## Decision

The CΔ projection is made in every build, from annotations, by compiler code. An import with
`Project` is projected in the build as its stubs are, so it never drifts; a library's annotation
package commits only the surface of its projection, which `cdc project --check` compares, so a
corrected fact is reviewed as a diff. The projection generates declarations, since comptime creates
none, with bodies over generic helpers of the std; it is compiler code, so the interpreter is not on
its path. kabic's reader, classifier, conventions and checks survive as cases, analyses, options and
`--check`; its model, its ClangSharp bindings and its extensions are dropped.

## Consequences

Not recorded.
