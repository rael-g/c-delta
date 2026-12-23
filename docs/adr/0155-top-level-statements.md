# 155. Top-level statements

Date: 2026-11-25

## Status

Accepted

## Context

Short programs and scripts are a real use, as `cdc run file.cs` shows.

## Decision

Top-level statements are kept. C# makes them return only `void` or `int`, so `Try` goes through
`Std.Process.Run`, and the implicit `args` array is rejected.

## Consequences

Not recorded.
