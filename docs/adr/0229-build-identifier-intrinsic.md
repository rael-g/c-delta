# 229. Build identifier intrinsic

Date: 2026-12-04

## Status

Accepted

## Context

The identifier hashes the generated C, so it exists only after the backend runs and cannot be an IR
constant; the backend reads it from the constant it already emits.

## Decision

`StackTrace.BuildId()` is an IR intrinsic the C backend answers.

## Consequences

Not recorded.
