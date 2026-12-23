# 253. Comptime cache and interpreter budget

Date: 2026-12-05

## Status

Accepted

## Context

The tables depend only on the std, the compiler and the target, so one result serves every project
and every clean build; a scan of 2 MB that takes 49 s and 800 MB is a defect of the interpreter, and
an intrinsic for that scan would hide it from every other comptime program.

## Decision

Comptime results are cached per user, and the interpreter has a budget for the std's tables.

## Consequences

Not recorded.
