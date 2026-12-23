# 198. Derivation of std signatures

Date: 2026-12-04

## Status

Accepted

## Context

Writing every member by hand would copy .NET with noise, and letting the implementer choose would
make design of implementation.

## Decision

The std's signatures are derived from .NET by fixed rules, the rest are written in std.md, and
baselines show every change. The rules turn a .NET signature into a CΔ one (allocator first,
`Result` for what throws, illegal behavior for ranges), the members .NET lacks are given in full,
one equality serves every comparison, so `IEquatable<T>` joins the corelib and the span extensions
need no constraint, and the baselines of the std and the corelib put every change to their surface
in a reviewed diff.

## Consequences

Not recorded.
