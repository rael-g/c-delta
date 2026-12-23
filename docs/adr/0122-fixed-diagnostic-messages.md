# 122. Fixed diagnostic messages

Date: 2026-11-25

## Status

Accepted

## Context

Not recorded.

## Decision

Diagnostic messages are fixed per code; details go in notes.

## Consequences

The registry test can then compare messages exactly, and `CDelta.Diagnostics` needs no Roslyn.
