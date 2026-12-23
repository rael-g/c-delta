# 269. Fixed forms of the CΔ projection

Date: 2026-12-06

## Status

Accepted

## Context

Not recorded.

## Decision

The CΔ projection has fixed forms, and what it cannot yet project it refuses. Each annotation
projects to one form of [compiler/projection.md](../compiler/projection.md): an owner is a struct
with `Handle` and `Dispose`, a status a `Result` over a generated error enum with `Unknown`, a
two-call enumeration a pair of members over a span the caller owns, a text parameter a `CString`,
since a run-time `string` has no NUL and copying it would allocate behind the caller. A declaration
whose projection would expose a raw pointer, or needs a form not designed yet, keeps its raw import
and is listed as a refusal in the surface, so the projection grows by diffs of that file instead of
by guesses.

## Consequences

Not recorded.
