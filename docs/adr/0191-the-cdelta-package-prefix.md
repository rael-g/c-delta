# 191. The CDelta package prefix

Date: 2026-11-27

## Status

Accepted

## Context

Not recorded.

## Decision

Every package of the project is under the prefix `CDelta.`, reserved on NuGet. The official packages
and the projections, under `CDelta.Native.`, are published by the CI of their monorepos from the
project's account, so contributors change them by pull request and no other publisher can take a
name that looks like theirs. The .NET tool is `CDelta.Cli`, since the id `cdelta` already belongs to
another package; the command it installs is still `cdc`.

## Consequences

Not recorded.
