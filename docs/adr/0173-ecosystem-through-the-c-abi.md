# 173. Ecosystem through the C ABI

Date: 2026-11-26

## Status

Accepted

## Context

A new language needs years to grow an ecosystem; CΔ inherits all of them by wrapping instead of
rewriting.

## Decision

CΔ's ecosystem is every library reachable through the C ABI. Its own work concentrates on what
wrapping cannot give: annotations and projections that make a foreign library feel native. A large
framework that fails the std's criteria (its own event loop, allocator or global state) is not
rebuilt to meet them: it is projected as it is, in a package outside the std, and its rules are
accepted at its boundary. CΔ adds on top only a thin layer where comptime gives what the library
lacks, such as routes or bindings checked when compiling.

## Consequences

Not recorded.
