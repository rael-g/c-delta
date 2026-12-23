# 197. Exported types of dependencies in the header

Date: 2026-12-04

## Status

Accepted

## Context

Rejecting them would forbid a library from using the types of its own dependencies in its API, and
including the dependency's header has no header to include, since the CΔ code of every package is
compiled into the output.

## Decision

Exported types of dependencies reached by root exports are declared in the header, each in a guard
of its own with the major version.

## Consequences

A guard per type lets two headers carry one type, and the major version in it makes an incompatible
pair fail to compile instead of mixing layouts.
