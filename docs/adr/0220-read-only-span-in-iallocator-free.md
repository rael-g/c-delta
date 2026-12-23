# 220. Read-only span in IAllocator.Free

Date: 2026-12-04

## Status

Accepted

## Context

The std hands out allocated text as `string`, which converts only to a read-only span, and freeing
writes nothing to the memory, so the honest signature is the read-only one; it accepts both views
with no new member.

## Decision

`IAllocator.Free` takes a read-only span. Every allocating member returns exactly its allocation,
which `Free` needs.

## Consequences

Not recorded.
