# 209. foreach over enumerators

Date: 2026-12-04

## Status

Accepted

Amended by [379. Properties as in C#](0379-properties-as-in-c.md)

Amends [4. No invisible calls to user code](0004-no-invisible-calls-to-user-code.md)

## Context

Restricting `foreach` to spans turned every walk over a dictionary, a set, a directory or the runes
of a string into a `while` loop over `MoveNext`, in exactly the code the compiler of M10 is made of,
and the walk cannot be written as C# without a `Current` property. The keyword announces the calls
to `GetEnumerator`, `MoveNext`, `Current` and `Dispose` as `using` announces `Dispose`, which D004
already keeps, and the exception is one name in one shape whose meaning C# fixes, so no other
property returns with it.

## Decision

`foreach` over an enumerator is kept, and `Current` is the one instance property CΔ declares.

## Consequences

Not recorded.
