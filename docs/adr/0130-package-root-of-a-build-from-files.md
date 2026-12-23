# 130. Package root of a build from files

Date: 2026-11-25

## Status

Accepted

## Context

Not recorded.

## Decision

A build from files has the directory of the first file as its package root. Display paths of its
sources are relative to it, with `..` segments when a file is outside it.

## Consequences

Not recorded.
