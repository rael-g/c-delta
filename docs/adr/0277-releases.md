# 277. Releases

Date: 2026-12-06

## Status

Accepted

## Context

Not recorded.

## Decision

A release is a tag, and the tag's commit must pass the hosted level before anything is published.
The version lives only in the tag, so no commit bumps it; the packages are packed once, tested by
installing them, and attached to a GitHub release with notes written from the Conventional Commits.
Packages go to no NuGet feed until there is a reason to, and the workflow's dry run lets a change to
it be tried without publishing.

## Consequences

Not recorded.
