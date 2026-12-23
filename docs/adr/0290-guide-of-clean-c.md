# 290. Guide of clean CΔ

Date: 2026-12-07

## Status

Accepted

## Context

Readers coming from C fear manual memory and pointers, and from C# fear losing the collector; most
CΔ code touches neither, and a guide in `docs/guide/` shows it, one page per theme, each with a
short before and after.

## Decision

A guide shows clean CΔ, and every example in it runs. Every example is a sample the CI builds and
runs, shown from its file, so a guide that stops compiling fails the CI instead of going stale. A
projection of part of libc is one of them, to show a C library used as idiomatic CΔ. It is written
in M9 ([guide/README.md](../guide/README.md)).

## Consequences

Not recorded.
