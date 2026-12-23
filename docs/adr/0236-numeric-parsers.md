# 236. Numeric parsers

Date: 2026-12-04

## Status

Accepted

## Context

A grammar of CΔ's own would make `int.Parse(" 42")` mean something else than in C#, which the review
counts as a defect; .NET's styles already accept every text the formatting writes, and culture is
the only part CΔ drops.

## Decision

The numeric parsers are .NET's with the invariant culture and default styles.

## Consequences

Not recorded.
