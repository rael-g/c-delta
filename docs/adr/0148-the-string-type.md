# 148. The string type

Date: 2026-11-25

## Status

Accepted

Supersedes [11. UTF-8 text](0011-utf-8-text.md)

## Context

Text is too common for `ReadOnlySpan<byte>` and free functions; Roslyn accepts a struct
`System.String`, so CΔ keeps C#'s own name, literals, `==`, `switch` and `foreach` with no class, no
GC and no hidden allocation.

## Decision

`string` is UTF-8 text: a corelib struct of pointer and length. Bytes are reached through `Bytes`
and `Slice`, never through C#'s `Length` and indexers (D156); characters are `Rune`, and `char`
remains only for constants. Positions and counts in text live in `s.Bytes`, never on `string`: C#
counts UTF-16 units and CΔ UTF-8 ones, so any accented letter would make the same member give
another number. Members that expose no unit (`StartsWith`, `Split`, `Trim`, `==`) behave as in C#,
and `EnumerateRunes()` keeps its BCL name and result.

## Consequences

Not recorded.
