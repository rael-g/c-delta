# 299. Constant arrays of a header

Date: 2026-12-10

## Status

Accepted

## Context

A header may define a `static const` array of structs with a constant initializer, as a list of
descriptors, and a macro giving its length with `sizeof`.

## Decision

A constant array of a header is a span. The array is imported as a `public static ReadOnlySpan<T>`
property over the header's object, of its length, and the length macro, an integer constant
expression, as a constant, so neither stays a hand-written `[CMacro]`.

## Consequences

Not recorded.
