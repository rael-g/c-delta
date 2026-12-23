# 215. Mistakes of the calling code

Date: 2026-12-04

## Status

Accepted

## Context

.NET throws `ArgumentException` for an enum outside its members or a mode its other arguments
exclude, and rule 2 turned every throw into a result, which would give `IoError` a member that no
handling can recover from, since only changing the code does.

## Decision

A mistake of the calling code is illegal behavior, and only conditions of the input or the
environment are results. Such arguments are mistakes as an index out of range is, so they take its
answer; seeking before the start of a file or on a pipe depends on the file and stays an error, with
members of its own.

## Consequences

Not recorded.
