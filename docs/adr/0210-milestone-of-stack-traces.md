# 210. Milestone of stack traces

Date: 2026-12-04

## Status

Accepted

## Context

The std's tests and the port of M10 are where panics happen and where their frames pay, and
resolving them needs the toolchains and runners of the step before. Work in no milestone is
invisible to the implementer, which is how D199 went unplanned.

## Decision

The stack traces of D199 are a step of M7, and every decision that adds work names its milestone.

## Consequences

Not recorded.
