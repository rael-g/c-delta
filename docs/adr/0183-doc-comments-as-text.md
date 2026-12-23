# 183. Doc comments as text

Date: 2026-11-26

## Status

Accepted

Amended by [267. Annotation vocabulary](0267-annotation-vocabulary.md)

## Context

No doc tag is read before the clean room records the vocabulary, since a tag read early would fix a
syntax the clean room has not chosen.

## Decision

Doc comments are text, and doc tags wait for the clean room of D170. A doc comment itself is not an
annotation but text, carried as the attribute `cdelta.Doc`, so the C import, the export header and
the IDE show it today.

## Consequences

Not recorded.
