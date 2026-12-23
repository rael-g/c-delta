# 263. Comptime validation in libraries

Date: 2026-12-05

## Status

Accepted

## Context

Most of what a source generator writes is tables and dispatch computed from a type's declaration,
which comptime computes from `TypeInfo` with no generated source; a hook is left only for
declarations the IDE must see.

## Decision

A library validates a type at comptime as an analyzer would, so generation is the exception. Three
gaps kept such a library behind an analyzer, and close here: `CompileError` takes the location of
the field or method it rejects, `AttributeInfo.Is` takes the attribute's class through `typeof`,
generic ones included, instead of comparing names, and `TypeInfo.DeclaringType` lets a hook complete
a nested type. Helpers for writing the declarations a hook generates wait for real hooks to show
what they need.

## Consequences

Not recorded.
