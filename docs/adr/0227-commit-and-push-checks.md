# 227. Commit and push checks

Date: 2026-12-04

## Status

Accepted

Amended by [254. Conformance modes before a push](0254-conformance-modes-before-a-push.md)

## Context

The full CI took ten minutes, and run on every commit it slowed the work more than any defect it
caught: half of it ran the host conformance a second time, and the rest ran 684 independent cases
one after another on a machine of twelve threads. Removing the repetition and running cases side by
side keeps every check and makes it fast, and a check of the build, the unit tests and one mode
catches most regressions in seconds, leaving the other modes and targets for the push, which is when
others see the work.

## Decision

A fast check runs before every commit and the full CI before every push. Budgets keep both fast as
the suite grows. Built in M7, before its next step.

## Consequences

Not recorded.
