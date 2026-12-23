# 282. Compile-time dependency injection

Date: 2026-12-07

## Status

Accepted

## Context

A container that resolves services at run time reflects over types and allocates behind the caller,
so CΔ keeps explicit passing as the language's answer.

## Decision

Dependency injection is composed when compiling. When the wiring of a large program grows past what
is pleasant to write, an official package `CDelta.Composition` declares the composition with
attributes and a compilation hook writes the code that builds it, the code explicit passing would
be, so a missing or ambiguous dependency is a compile error and nothing is looked up at run time.
Bindings are facts about the container: the types it builds take their dependencies through their
constructors and know nothing of it. A composition is a root, held only by a local variable of the
method that creates it, so it cannot become a service locator: no type can reach into it for a
dependency ([composition.md](../composition.md)).

## Consequences

Not recorded.
