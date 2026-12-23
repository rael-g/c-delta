# 214. Formatting

Date: 2026-12-04

## Status

Accepted

## Context

No call gave formatted text owned by an allocator, and C# programmers look for formatting on
`string`, so `string.Format` takes a buffer or an allocator with an interpolated string, and
`Fmt.To` goes so that one call does one thing. Formatting is a service over data, as equality is
with `IEqualityComparer<T>`: a separate formatter gives one value several texts and formats types
its package does not own, and a data type that is its own formatter is the shortcut for its one
usual text, as `IEquatable<T>` is for equality.

## Decision

Text is formatted into a `string` by `string.Format`, and text other than the default comes from a
formatter, any type that implements `IFormattable`. `ToString()` stays not overridden: it returns
text with nowhere to keep it, so a formatter writes to the `IWriter` it is given, with no limit on
its length and reusing the formatting of the fields, and a static `IsValidFormat` keeps its
specifiers checked at comptime as the primitives' are.

## Consequences

Not recorded.
