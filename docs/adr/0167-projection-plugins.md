# 167. Projection plugins

Date: 2026-11-26

## Status

Accepted

## Context

Not recorded.

## Decision

Projections can be plugins in any language. As `protoc` does, `cdc` hands the declarations and
analyses to an external program over standard input and writes what it returns, so each language's
community writes its own backend in its own language.

## Consequences

Not recorded.
