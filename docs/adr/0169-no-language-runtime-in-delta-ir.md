# 169. No language runtime in Delta IR

Date: 2026-11-26

## Status

Accepted

## Context

Reaching everything C reaches is enough to express any runtime written in C, so a language with a
collector or exceptions compiles through the IR with its runtime's sources, as Nim compiles its
runtime with its programs.

## Decision

Delta IR knows no language runtime; a frontend brings its own. The IR gains only what runtimes need
from C (frame addresses, guaranteed tail calls, assembly), never a model of one language.

## Consequences

Not recorded.
