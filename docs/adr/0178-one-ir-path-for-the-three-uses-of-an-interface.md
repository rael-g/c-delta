# 178. One IR path for the three uses of an interface

Date: 2026-11-26

## Status

Accepted

## Context

Not recorded.

## Decision

The three uses of an interface share one path in the IR. A `union` names the interface it came from,
as a `dyn<I>` does through its type; every member gets an `Impl` like any implementer, so default
methods and constraints take the same path; and a call on a union value is its own callee,
`union(Operand, method)`, never a `dyn`: a table read at run time and a `switch` on the tag are
different operations. Its operand points at the union, so a method that mutates its struct mutates
the member held in the union, as a mutation through a C# interface changes the object it holds. The
methods of an interface are indexed bases first: each base in `extends` order with its own bases
before it, depth first, a base reached twice kept only at its first position, then the interface's
own methods, so the table of an interface begins with the table of its first base, the layout a C
programmer writes by hand. A default method body is one generic function over the implementer,
`Self`, listed by every `Impl` that does not override it, so it is compiled once per implementing
struct by instantiation and serves the three uses alike. Its receiver follows C#, where a generic
call on a struct reaching a default method boxes a copy: a `constrained` call that resolves to a
default passes a copy of the receiver, unless the receiver is already the `this` of a default; a
`dyn` passes the object it points at, and a union the member it holds.

## Consequences

Not recorded.
