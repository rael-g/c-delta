# 21. Delegates

Date: 2026-11-24

## Status

Accepted

## Context

Not recorded.

## Decision

Delegates are values of two pointers (function and context), never multicast. Capturing lambdas
capture variables by reference into a stack frame struct; escaping the frame is the programmer's
responsibility except for the direct escapes `CD2002` rejects.

## Consequences

Not recorded.
