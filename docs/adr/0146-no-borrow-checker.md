# 146. No borrow checker

Date: 2026-11-25

## Status

Accepted

## Context

A borrow checker needs move semantics and lifetime syntax that C# lacks, and an optional one proves
little.

## Decision

No borrow checker; memory safety help is opt-in and lives outside the compiler.

## Consequences

Roslyn's ref safety on `ref struct` types gives checked views for free, an analyzer package gives
lints, and the debug allocator and pools catch the rest at run time.
