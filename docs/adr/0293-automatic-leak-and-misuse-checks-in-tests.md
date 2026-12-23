# 293. Automatic leak and misuse checks in tests

Date: 2026-12-09

## Status

Accepted

## Context

The std's own tests were written before D286 over an allocator of their own that counted blocks, and
checked a leak only where a test asserted the count, so a write past a block or a double free inside
a collection went unseen while every test passed. A check that each test must remember is not a
check.

## Decision

A test gets leak and misuse checks without asking for them. Every test that allocates takes
`Testing.Allocator()`, whose leaks fail the test by themselves, and a test of what happens when
allocating fails wraps it in `Testing.FailingAllocator`, which fails after a count instead of
replacing the allocator that checks. No test keeps an allocator of its own, and no test asserts a
count of live blocks.

## Consequences

Not recorded.
