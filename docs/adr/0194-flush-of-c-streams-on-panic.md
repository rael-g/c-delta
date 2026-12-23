# 194. Flush of C streams on panic

Date: 2026-12-03

## Status

Accepted

## Context

CΔ's own streams write without a buffer, but C code a program links may write through `stdio`, and
`abort` discards what is buffered, so the libc helper that writes to standard error calls
`fflush(NULL)` first. Flushing only in test builds is rejected, since a test would then show output
the real program loses when it panics; a flush that faults on corrupted state loses the message,
which the process was losing anyway.

## Decision

A panic flushes C's buffered streams before its message, in every build.

## Consequences

Not recorded.
