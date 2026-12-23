# 287. Design tracking script

Date: 2026-12-07

## Status

Accepted

## Context

Documents written before the code never go stale, but they may describe a future, and a promise of
an accepted milestone can stay without code, as the debug allocator's did.

## Decision

A script tells which part of the design is not built yet. Marking the documents would go stale in
turn, so `eng/design.sh` compares their structured parts with the code and traces their normative
tables to tests, lists what is designed and not built with its milestone, and fails for an accepted
milestone; the generated reference stays the answer to what exists. It is built in M9
([compiler/engineering.md](../compiler/engineering.md#design-against-the-code)).

## Consequences

Not recorded.
