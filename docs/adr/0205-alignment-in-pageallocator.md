# 205. Alignment in PageAllocator

Date: 2026-12-04

## Status

Accepted

## Context

Refusing alignments above 4096 failed requests the OS can serve and was wrong on targets with larger
pages.

## Decision

`PageAllocator` gives any power-of-two alignment by mapping more and keeping the aligned part. An
alignment that is not a power of two is illegal behavior for every allocator, since none can meet
it.

## Consequences

Mapping `size + alignment` costs only address space, which POSIX trims and Windows keeps reserved,
and the page size is read from the OS.
