# 138. Slicing in the IR

Date: 2026-11-25

## Status

Accepted

## Context

Not recorded.

## Decision

Slicing is one IR rvalue over a slice or array place.

## Consequences

It never copies an array, gives the core one place to check bounds, and replaces the `array.slice`
cast.
