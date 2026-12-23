# 321. Field visibilities without file

Date: 2026-12-17

## Status

Accepted

## Context

D317 listed `file` among the visibilities of a field, but `file` applies only to a type, and Roslyn
refuses it on a member.

## Decision

A field takes `public`, `internal` or `private`, not `file`. A field private to its file is a field
of a `file` type.

## Consequences

Not recorded.
