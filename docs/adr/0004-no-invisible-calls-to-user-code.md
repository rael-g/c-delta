# 4. No invisible calls to user code

Date: 2026-11-24

## Status

Accepted

Amended by [209. foreach over enumerators](0209-foreach-over-enumerators.md)

Amended by [379. Properties as in C#](0379-properties-as-in-c.md)

Amended by [385. Record structs as in C#](0385-record-structs-as-in-c.md)

Amended by [392. Operators, conversions, indexers and Deconstruct as in C#](0392-operators-conversions-indexers-and-deconstruct-as-in-c.md)

Amended by [393. Events over handlers an allocator gives](0393-events-over-handlers-an-allocator-gives.md)

## Context

Not recorded.

## Decision

No user code can make syntax call user code invisibly. Properties, indexer setters, implicit
conversions, events, finalizers and `Deconstruct` are removed. The corelib declares such members
because Roslyn needs them, and the compiler implements them as intrinsics. Exceptions kept: `using`
(the keyword announces the `Dispose` call), interpolated string handlers (the `$` announces the
formatting calls), operators and explicit conversions on user types (D143), indexer getters (D150),
and getter-only static abstract properties with their implementations (D153).

## Consequences

Not recorded.
