# 181. C macros in the IR

Date: 2026-11-26

## Status

Accepted

## Context

Not recorded.

## Decision

A C macro is a function of the IR with linkage `c.macro`. The linkage carries the macro's name or
template, and the function is called `direct` like any other, so generics, instantiation and the
backend take their usual path for every `[CMacro]` of D030. An object-like macro of a constant
address is such a function with no parameters, so a read of its field is a value and never a place,
and the field's address does not exist (`CD6012`).

## Consequences

Not recorded.
