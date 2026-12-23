# 250. No PackageReference in recipes

Date: 2026-12-04

## Status

Accepted

## Context

Restore never reads a recipe, so such a package would be neither restored nor locked.

## Decision

A recipe holds no `PackageReference`.

## Consequences

Not recorded.
