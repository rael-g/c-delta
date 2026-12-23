# 145. Errors in the IR

Date: 2026-11-25

## Status

Accepted

## Context

The frontend cannot know the program-wide numbers, and an enum's declared values are not error
codes, so the IR names errors until the core numbers them.

## Decision

Errors are symbolic values in the IR; enums become errors through casts by member name. A `result`
is read with the same projections as an optional, and every read is checked in safe modes, leaving
the redundant test after a branch to the C compiler.

## Consequences

Not recorded.
