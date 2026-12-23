# 297. Const struct pointers as in parameters

Date: 2026-12-10

## Status

Accepted

## Context

Most functions of a C library that take a struct take a pointer to one they only read during the
call, a descriptor or a set of options, and refusing each as a raw pointer left whole APIs raw.

## Decision

A `const` pointer to a plain struct is `in T`. A `const` pointer to a struct that is not an owner, a
table, a text or a sequence, with no `ann.optional` and no `ann.kept`, now projects as `in T`, one
element passed by address and never null, the same as a struct whose type has `ann.tag`. A pointer
the callee keeps still needs its lifetime stated, so `ann.kept` leaves it refused; a pointer that
may be null says `ann.optional` and stays refused; and a non-`const` pointer says what the callee
does with `ann.out` or `ann.inout`, since it may also be an array.

## Consequences

Not recorded.
