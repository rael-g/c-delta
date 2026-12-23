# 171. Growth of the IR

Date: 2026-11-26

## Status

Accepted

## Context

Not recorded.

## Decision

The IR grows by need, always lowerable to C, with dialects for single languages. Higher constructs
save frontends from repeating lowerings and keep meaning for comptime and projections, but each one
costs every component of the compiler; so none enters without a frontend that needs it, a C lowering
and an interpreter semantics.

## Consequences

Not recorded.
