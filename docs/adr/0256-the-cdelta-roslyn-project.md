# 256. The cdelta-roslyn project

Date: 2026-12-05

## Status

Accepted

## Context

Not recorded.

## Decision

`cdelta-roslyn` is the project `src/CDelta.Roslyn`, and the `roslyn` end to end case runs only at
the hosted level. Publishing takes about 60 s, more than an end to end case may take, so `eng/ci.sh
--full` publishes it as a step and the case runs the C program; trimming changes only with Roslyn or
the frontend, which the managed suite already checks before every push. Until `cdc` is native
nothing else calls the library, so it has the spike's functions now and the rest of its API in M10.

## Consequences

Not recorded.
