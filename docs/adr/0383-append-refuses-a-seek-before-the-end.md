# 383. Append refuses a seek before the end

Date: 2026-12-31

## Status

Accepted

Amends [223. Append mode](0223-append-mode.md)

## Context

D223 let a file opened with `Append` seek anywhere and still write at the end, so a C# program
that seeks back and writes behaved differently.

## Decision

A `Seek` of a file opened with `Append` to a position before its end is `InvalidSeek`, as .NET
refuses it. Writes go to the end the file has when they happen.

## Consequences

Not recorded.
