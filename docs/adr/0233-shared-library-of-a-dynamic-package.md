# 233. Shared library of a Dynamic package

Date: 2026-12-04

## Status

Accepted

## Context

It travels next to the output and is never installed for others, so a version in its name only adds
links, and C sources carry no export marks, so the default visibility is the only one that lets the
program reach them.

## Decision

A `Dynamic` package's C is an unversioned shared library that exports every external symbol.

## Consequences

Not recorded.
