# 393. Events over handlers an allocator gives

Date: 2026-12-31

## Status

Accepted

Amends [4. No invisible calls to user code](0004-no-invisible-calls-to-user-code.md)

## Context

An event of C# keeps a multicast delegate that every `+=` grows on the collected heap, so D004
removed events. A CΔ delegate is a function and a context and holds no list.

## Decision

Events are kept as in C#. The handlers of a field-like event live in an `EventHandlers<T>` of the
std, which takes an allocator at construction and converts to the delegate that calls each handler;
the type that declares the event assigns it, and the compiler implements `+=` and `-=` on the event
as adding and removing a handler, with `[AllocationPanic]`. Every delegate is `IDisposable`, and
`Dispose` frees what it holds: the handlers of an `EventHandlers<T>`, or the cell of a callback C
keeps.

## Consequences

`CD1006` is retired.
