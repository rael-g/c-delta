# 105. Translation units of a program

Date: 2026-11-24

## Status

Accepted

## Context

Not recorded.

## Decision

One translation unit per program, plus a second with what needs libc headers.

## Consequences

The program's unit includes no header that declares functions, so `[DllImport]` prototypes never
conflict with libc's (D129).
