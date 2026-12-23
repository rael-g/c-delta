# 170. Language-neutral annotations

Date: 2026-11-26

## Status

Accepted

Amended by [267. Annotation vocabulary](0267-annotation-vocabulary.md)

## Context

Not recorded.

## Decision

Annotations are language-neutral facts on IR declarations. What enriches a C header for C# today
enriches any frontend's declarations for any backend: the vocabulary is defined on IR concepts, and
a manifest names declarations by IR key, so neither end is tied to C or to C#. The vocabulary comes
from a clean room aimed at the CΔ projection: projections of real APIs written by hand without
kabic's output, each fact becoming an annotation only if it also means something in C#; how a
language shows a fact is policy of its projection, never IR. CΔ comes first because CΔ consumes it,
and the C# projection is its shape with the std swapped for the BCL, so code over a library looks
alike in both.

## Consequences

Not recorded.
