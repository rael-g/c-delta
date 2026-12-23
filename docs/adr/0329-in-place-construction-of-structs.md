# 329. In-place construction of structs

Date: 2026-12-19

## Status

Accepted

## Context

`T x = new T(...)` ran the constructor on a temporary and copied the temporary into `x`, so a
constructor that kept a reference to a field of `this`, as `Interface<I>.Of(ref field)` does, left
it pointing into memory the C compiler then reused; C# builds such a value in place, and the same
source meant two things (D156).

## Decision

A struct initialized by `new` is built where it is stored. The constructor of a struct runs on the
storage that receives it: the local of a declaration, the target of an assignment to a local or a
field, and the value of a `return`, so `this` in a constructor is the value its caller sees. Where
the target may be read by the arguments, as in `x = new T(x.A)`, the arguments are evaluated before
the constructor writes it, as C# does.

## Consequences

Not recorded.
