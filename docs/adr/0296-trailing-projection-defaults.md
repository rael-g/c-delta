# 296. Trailing projection defaults

Date: 2026-12-10

## Status

Accepted

## Context

A C parameter list may give a value a caller has no reason to choose to a parameter followed by one
that has none, and C# allows a default argument only after the last required parameter. Moving
parameters would break the order C defines and the reader expects, and dropping the default would
hide an annotation someone wrote.

## Decision

A default argument of a projection is a trailing one. So `ann.default` on a parameter followed by a
projected parameter without one is `CD6022` on the annotation, and the manifest says which it means:
a default on every parameter after it, or none.

## Consequences

Not recorded.
