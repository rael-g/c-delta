# 126. Error return trace of handled errors

Date: 2026-11-25

## Status

Accepted

## Context

Not recorded.

## Decision

A handled error removes its entries from the error return trace. `Catch` and `TryGet` save and
restore the trace length, so a trace shows only the error in flight.

## Consequences

Not recorded.
