# 216. Buffered line reading

Date: 2026-12-04

## Status

Accepted

## Context

A reader with a full buffer cannot look past it to learn whether the line ends there, so the only
rule that a fixed buffer can keep is that the line and its terminator fit; the caller then sizes the
buffer for its longest line plus the terminator, and the same answer covers a last line without one.

## Decision

A buffered line is read with its terminator.

## Consequences

The start of a long line stays readable, so `StreamTooLong` loses nothing the caller might want.
