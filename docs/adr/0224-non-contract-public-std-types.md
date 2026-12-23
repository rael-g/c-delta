# 224. Non-contract public std types

Date: 2026-12-04

## Status

Accepted

Amended by [317. Field visibility](0317-field-visibility.md)

## Context

A field that is not contract is still public, and a public field needs a public type, so state
shared by several std types needs one; the rule that already marks such fields marks it too, the
baseline still lists it, and the 1.0 rule exempts it, instead of repeating the state in every type
that holds it.

## Decision

A public std type that is not contract starts with `_`, as such a field does.

## Consequences

Not recorded.
