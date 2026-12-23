# 258. Compilation hooks over a hook view

Date: 2026-12-05

## Status

Accepted

## Context

The interpreter already runs IR and answers reflection from IR declarations, so a hook needs only
what the IR lacked: the namespace and the `partial` of a declaration, a type the binding could not
resolve, and intrinsics for references and for what a hook writes.

## Decision

A compilation hook is ordinary comptime over a hook view of the IR. The view is lowered from the
first binding, holding every declaration but only the bodies the hooks reach, so the errors of code
that waits for generated sources never stop the hooks. A hook whose own code has errors does not
run, and its errors are reported by the second binding, which alone can tell a reach into a
generated source. Its output is cached in the project, keyed by what it can read, positions
included, since a stored diagnostic points at them; editing a body that moves no declaration reruns
no hook that did not ask for references.

## Consequences

Not recorded.
