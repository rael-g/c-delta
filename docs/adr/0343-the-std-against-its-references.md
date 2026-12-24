# 343. The std against its references

Date: 2026-12-24

## Status

Accepted

Amends [318. Performance arc](0318-performance-arc.md)

Amends [193. Review in M11](0193-review-in-m11.md)

## Context

The std reimplements in CΔ much of what mature C libraries already provide: a general allocator,
hash collections, sorting, the formatting and parsing of numbers, UTF-8 and case mapping, paths
and processes. Each has only its own tests, and the Performance arc measures each against its own
history; nothing shows that it is as fast or as safe as the library it stands beside. A memory
defect in one of them is a defect of every CΔ program, and D333 showed that a reference gives the
only bar that means something.

## Decision

Every such component of the std has a reference: the C library that provides the same service.
In M11 each is tested against it for correctness and safety: the same random inputs give the same
results, the parsers are fuzzed, the conformance data a standard publishes pass, and the std's
tests run under the address and undefined behavior sanitizers of the C compiler. In the
Performance arc each is measured against it on every target, with a budget that is a multiple of
the reference, as D333 does for the allocator. A component that fails either ends fixed or
replaced by a std type over the C library, since a library that already solves the problem is
used instead of reimplemented.

## Consequences

The std is held to the libraries it competes with, and a reimplementation that loses becomes a
wrapper, not a debt. M11 grows by one item per component, and the Performance arc by one
benchmark each.
