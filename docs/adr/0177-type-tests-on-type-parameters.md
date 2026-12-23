# 177. Type tests on type parameters

Date: 2026-11-26

## Status

Accepted

## Context

Not recorded.

## Decision

A type test on a type parameter folds through type constants. It needs no comptime interpreter:
`typeof(X)` is a constant of type `comptime.type` that instantiation substitutes like any type, `==`
and `!=` on two of them are a `binop` that constant folding resolves, and `value is int i` on a `T`
is a `branch` on that `binop` whose taken side binds `i` with `cast bitcast`, the other side removed
before any stage checks it.

## Consequences

Not recorded.
