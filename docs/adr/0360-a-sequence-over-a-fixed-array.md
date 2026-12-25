# 360. A sequence over a fixed array

Date: 2026-12-25

## Status

Accepted

Amends [267. Annotation vocabulary](0267-annotation-vocabulary.md)

## Context

A description often holds a fixed array and a count of the entries in use, as the formats of a
render target, at most eight. The fixed array was a field of its element type, and `ann.sequence`
on it had no form, so the count was a separate field the caller kept in step by hand.

## Decision

- `ann.sequence(count)` on a fixed array field is a span of the first `count` elements, read with
  a method named after the field, and written with `With<Field>(span)`, which copies the span into
  the array and sets the count; a span longer than the array panics, as a checked conversion does.

## Consequences

A fixed array with a count reads and writes as a list of the entries in use, without a pointer to
keep alive. Its length is bounded by the array, which a span longer than it breaks loudly.
