# 135. Misaligned explicit field offsets

Date: 2026-11-25

## Status

Accepted

## Context

C headers contain packed layouts, and a misaligned reference would be illegal behavior that is
always wrong.

## Decision

Misaligned explicit field offsets are valid and packed in C; references to such fields are rejected
(`CD2008`).

## Consequences

Not recorded.
