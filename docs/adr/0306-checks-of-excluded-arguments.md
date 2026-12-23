# 306. Checks of excluded arguments

Date: 2026-12-16

## Status

Accepted

## Context

Not recorded.

## Decision

An argument the callee excludes is a check of its own. A member of the corelib or the std that .NET
makes throw for a combination of arguments is illegal behavior. Its check is the kind `argument`, so
the panic names the rule broken, not an index out of range.

## Consequences

Not recorded.
