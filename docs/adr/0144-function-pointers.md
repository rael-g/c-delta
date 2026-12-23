# 144. Function pointers

Date: 2026-11-25

## Status

Accepted

## Context

CΔ has no managed code, so C#'s managed and unmanaged function pointers mean the same thing; the
plain form needs no `[UnmanagedCallersOnly]` on callbacks.

## Decision

`delegate*<...>` is the C function pointer. The unmanaged form remains only to name a non-default
calling convention.

## Consequences

Not recorded.
