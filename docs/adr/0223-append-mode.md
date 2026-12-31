# 223. Append mode

Date: 2026-12-04

## Status

Accepted

Amended by [383. Append refuses a seek before the end](0383-append-refuses-a-seek-before-the-end.md)

## Context

Append exists for logs and for files that several processes extend, and only the OS knows the end at
the moment of a write: `O_APPEND` and `FILE_APPEND_DATA` give it in one step, while .NET's rule,
writes at the position and no seek before the length on open, keeps a second field that another
appender makes wrong.

## Decision

A file opened with `Append` writes at its end, whatever the position.

## Consequences

A C# program that seeks within an appended file and writes there behaves differently, a departure
the `File` paragraph states.
