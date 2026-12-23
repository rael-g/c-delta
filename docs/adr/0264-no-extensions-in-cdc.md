# 264. No extensions in cdc

Date: 2026-12-05

## Status

Accepted

## Context

The migration plan had `cdc project` load extensions such as kabic's factories, which a native `cdc`
could only do by loading foreign native code into the compiler, against the reason for D245.

## Decision

`cdc` loads no extension. An extension of the CΔ projection is a compilation hook of the library's
package, which the interpreter runs sandboxed; an extension of another language is part of that
language's plugin, which already runs as its own process.

## Consequences

Not recorded.
