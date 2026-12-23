# 142. No garbage collection

Date: 2026-11-25

## Status

Accepted

## Context

Automatic strategies need hidden calls or a runtime, and their explicit versions remove no work.

## Decision

No garbage collection or automatic reference counting in the language or the std. Arenas and pools
with handles remove the work instead, and are the std's answer; a conservative collector can only be
a package, behind `IAllocator`.

## Consequences

Not recorded.
