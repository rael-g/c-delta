# 162. Source dependencies between packages

Date: 2026-11-26

## Status

Accepted

Amended by [356. The C of the std is private to each output](0356-the-c-of-the-std-is-private-to-each-output.md)

## Context

Monomorphized generics, comptime and cross-package inlining need the bodies, and CΔ's own types have
no C form worth freezing.

## Decision

CΔ packages depend on each other as source; there is no CΔ ABI.

## Consequences

Binary distribution goes through the C ABI and the CΔ projection; the object cache keeps rebuilding
dependencies cheap.
