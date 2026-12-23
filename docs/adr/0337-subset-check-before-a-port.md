# 337. Subset check before a port

Date: 2026-12-23

## Status

Accepted

## Context

The portable rules of the architecture are kept by hand, and the C# of a component still holds LINQ
and .NET string calls the subset rejects.

## Decision

A component is checked against the subset before it is ported. Before a component is ported, its C#
sources are bound as a CΔ project, and the diagnostics of the subset checker are the list of what
the port changes. A std member the port needs and the std lacks is a question for the design, never
a helper written inside the compiler.

## Consequences

Not recorded.
