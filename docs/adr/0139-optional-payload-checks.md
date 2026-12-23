# 139. Optional payload checks

Date: 2026-11-25

## Status

Accepted

## Context

Not recorded.

## Decision

An optional's payload is variant `0`, and every read of it is checked in safe modes. The core does
no flow analysis to elide checks.

## Consequences

Not recorded.
