# 252. Embedded files of a package

Date: 2026-12-05

## Status

Accepted

## Context

The path of an `Embed` is a constant, so the compiler knows every file without an item that could be
forgotten and break the package only for its consumers.

## Decision

A package carries the files its sources embed, listed by `cdc` from the `Embed` calls.

## Consequences

Not recorded.
