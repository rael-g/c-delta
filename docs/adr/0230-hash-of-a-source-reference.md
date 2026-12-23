# 230. Hash of a source reference

Date: 2026-12-04

## Status

Accepted

## Context

A digest of an archive's bytes breaks when a host compresses it again, and a commit has no bytes of
its own; hashing what lands in the content root gives one rule for every form, independent of any
tool's output format, and lets an archive and a commit of the same files share a lock.

## Decision

The hash of a source reference is of the files it delivers, in a listing CΔ defines.

## Consequences

Not recorded.
