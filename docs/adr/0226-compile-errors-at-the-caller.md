# 226. Compile errors at the caller

Date: 2026-12-04

## Status

Accepted

## Context

A comptime check in a library is about its caller's code, and an error inside the library points the
user at code they did not write; the attribute moves it out through every method that carries it, so
a chain of std helpers reports at the hole, and the note keeps the library's place for whoever
maintains it.

## Decision

`[CompileErrorAtCaller]` reports a library's `CompileError` where its user called it.

## Consequences

Not recorded.
