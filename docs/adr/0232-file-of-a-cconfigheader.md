# 232. File of a CConfigHeader

Date: 2026-12-04

## Status

Accepted

## Context

MSBuild reserves `Output`, and the documents named it because nothing checked a name against
MSBuild; the test makes the table of items a contract MSBuild has accepted.

## Decision

The file of a `CConfigHeader` is its `Header`, and a test evaluates every documented item in
MSBuild. Built in M7.

## Consequences

Not recorded.
