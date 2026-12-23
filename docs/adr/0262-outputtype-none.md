# 262. OutputType None

Date: 2026-12-05

## Status

Accepted

## Context

A CΔ package for other CΔ packages is compiled into each consumer, so built alone it has nothing to
emit; `None` binds and checks it, which a `Library` would do while also writing a C library nobody
asked for.

## Decision

`OutputType` `None` checks a package and produces nothing.

## Consequences

Not recorded.
