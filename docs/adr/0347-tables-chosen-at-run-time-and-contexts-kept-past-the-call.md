# 347. Tables chosen at run time and contexts kept past the call

Date: 2026-12-24

## Status

Accepted

Amends [303. Pointers to values of the caller's type](0303-pointers-to-values-of-the-caller-s-type.md)

Amends [301. Slots that share a context field](0301-slots-that-share-a-context-field.md)

Amended by [371. A C callback is a delegate with the C ABI](0371-a-c-callback-is-a-delegate-with-the-c-abi.md)

## Context

Two forms of C left functions refused as `raw pointer`. A `void` pointer can be a table whose type
a run-time name decides, as a registry that hands back the instance registered under a name does:
`ann.typed` gives a `ref T` to a value, not an interface value of a table. And a callback whose
context must live as long as an owner, `ann.context(scope: owner)`, or as what `ann.kept` names,
had no projection: the delegate of `scope: call` lives on the caller's frame.

## Decision

`ann.typed(table)` marks a pointer, returned, passed or written through `ann.out`, as a table of
the `self` or `object` form that the caller chooses; the projection is generic over the table's
interface and converts through the bridge `[CTable]` names, and another form is `CD6024`. A
callback with `scope: owner` or `scope: kept` is an `Interface<I<Callback>>` whose object the
caller keeps alive, as the context of a struct field already is (D301), since CΔ allocates
nothing behind the caller; C# keeps a `GCHandle` until the owner is disposed or what `ann.kept`
names is released; Zig takes a context pointer the caller keeps alive.

## Consequences

A registry of tables and a callback registered on an owner are projected instead of refused. In
CΔ and Zig the lifetime of the context is the caller's to keep, as with any context field; a
context that dies first is a dangling pointer the projection cannot see.
