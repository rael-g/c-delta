# 379. Properties as in C#

Date: 2026-12-31

## Status

Accepted

Amends [4. No invisible calls to user code](0004-no-invisible-calls-to-user-code.md)

Amends [153. Static abstract properties on structs](0153-static-abstract-properties-on-structs.md)

Amends [209. foreach over enumerators](0209-foreach-over-enumerators.md)

Supersedes [200. Properties as methods in the std](0200-properties-as-methods-in-the-std.md)

Amended by [392. Operators, conversions, indexers and Deconstruct as in C#](0392-operators-conversions-indexers-and-deconstruct-as-in-c.md)

## Context

D004 removed properties while every field was public (D136), when a property had little to guard.
Since D317 fields take a visibility, and a private field read and written through a public property
is how a C# struct keeps its state. Without properties the std turned .NET's properties into methods
(D200), and a C# reader who wrote `list.Count` got an error.

## Decision

Properties are kept as in C#: instance and static, with a body or automatic, `init`, `required`,
partial and `field`, in structs, interfaces and extension blocks. The type of a property is not a
`Result`: what can fail is a method.

## Consequences

`CD1004` is narrowed to a property whose type is a `Result`. The std keeps .NET's properties as
properties; a setter that would allocate is left out, since a member that allocates takes an
allocator. Indexer setters, events and implicit conversions stay removed.
