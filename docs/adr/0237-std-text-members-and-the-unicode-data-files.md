# 237. Std.Text members and the Unicode data files

Date: 2026-12-04

## Status

Accepted

## Context

The rules cannot derive members whose .NET versions return the builder, an array or
culture-dependent text, so they are listed. The data files are the definition of the characters, not
code of anyone's, and the std must compute its tables with no dependency on the host or the network,
so they are the one exception to keeping third-party work out of the repository.

## Decision

`StringBuilder`, `Split` and the case mappings are listed in `Std.Text`, and the Unicode data files
are kept in `lib/std/Unicode/` with their license. `EqualsIgnoreCase` maps to uppercase, as .NET's
`OrdinalIgnoreCase` does, so no case folding file is needed.

## Consequences

Not recorded.
