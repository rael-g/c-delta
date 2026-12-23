# 206. Equality and hashing in generic code

Date: 2026-12-04

## Status

Accepted

## Context

C# checks a generic body once, so no CΔ code can ask whether `T` implements `IEquatable<T>` and call
it, and reflection that could would be a second way to call members. The .NET name is what C# code
already writes and needs nothing new in the language, and the core, which sees every concrete type,
writes the equality and the hash the std defines.

## Decision

Generic code compares and hashes through `EqualityComparer<T>.Default`, which the core writes per
type, and a type with its own equality is hashed only by a comparer. A type with its own `Equals`
has no hash that agrees with it, since there is no `GetHashCode` to override, so the std refuses to
hash it instead of building a table that loses keys; `IEqualityComparer<T>` replaces `IHasher<T>`
and pairs equality with hashing as .NET does.

## Consequences

Not recorded.
