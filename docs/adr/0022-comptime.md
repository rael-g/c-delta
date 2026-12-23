# 22. Comptime

Date: 2026-11-24

## Status

Accepted

## Context

Not recorded.

## Decision

Comptime is CΔ code interpreted over IR with target semantics. Static initializers always run at
comptime; there is no static initialization at run time.

## Consequences

The std relies on it for what .NET leaves to run time: a format specifier, literal in every
interpolation, is checked against its type when compiling, and Unicode tables are computed from the
Unicode data files read with `Embed`, so no generated file is kept and no table is built at startup.
