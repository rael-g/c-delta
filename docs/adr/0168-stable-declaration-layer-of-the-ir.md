# 168. Stable declaration layer of the IR

Date: 2026-11-26

## Status

Accepted

## Context

Plugins and projections need declarations; nothing outside the compiler builds bodies yet, so
freezing them would only slow the compiler down.

## Decision

The declaration layer of the IR is the stable interface; bodies are internal.

## Consequences

Not recorded.
