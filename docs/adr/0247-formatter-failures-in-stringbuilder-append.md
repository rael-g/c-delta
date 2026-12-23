# 247. Formatter failures in StringBuilder.Append

Date: 2026-12-04

## Status

Accepted

## Context

Its writes fail only by running out of memory, already the allocation panic, so another error is a
broken formatter; returning a result would break the shape of .NET's `Append`, and `Fmt.Write`
exists for formatters that can fail.

## Decision

The interpolated `StringBuilder.Append` panics when a formatter fails.

## Consequences

Not recorded.
