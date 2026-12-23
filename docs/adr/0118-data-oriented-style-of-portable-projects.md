# 118. Data-oriented style of portable projects

Date: 2026-11-25

## Status

Accepted

## Context

Not recorded.

## Decision

Portable projects are written in a data-oriented style from the start, so that porting them is
mechanical: structs and integer indices into arenas instead of object graphs, errors as values, no
exceptions for control flow, no LINQ, no reflection, no `async`.

## Consequences

Not recorded.
