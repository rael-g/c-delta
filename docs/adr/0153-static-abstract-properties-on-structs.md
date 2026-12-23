# 153. Static abstract properties on structs

Date: 2026-11-25

## Status

Accepted

## Context

Generic math names static values as properties (`T.Zero`, `AdditiveIdentity`); without them a user
type could not implement the numeric interfaces. A static property is not read as a field of a
value, so the reason properties are removed does not apply; instance properties stay removed.

## Decision

A struct may implement getter-only static abstract properties.

## Consequences

Not recorded.
