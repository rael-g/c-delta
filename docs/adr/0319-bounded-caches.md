# 319. Bounded caches

Date: 2026-12-17

## Status

Accepted

## Context

A cache addressed by content grows with every change: each new version of a header makes new entries
and nothing removes the old ones, which is how a build directory of `zig` reaches tens of gigabytes.
A build directory of Make or Ninja holds one object per source, and a cache of compilations keeps a
maximum size; `cdc` keeps each of its caches bounded the same way.

## Decision

Every cache `cdc` writes is bounded. The caches of a project in `obj/cdelta/` keep only what the
last successful build of each configuration and target used, so they hold one build's worth, as a
build directory does. `zig` runs with its local cache in a directory `cdc` empties after the build,
since `cdc` caches objects itself, and its global cache, where the C library and runtime of each
target are built, in `<cache>/zig`. Entries of the user's cache unread for 30 days are deleted, as
comptime results already were, except packages and fetched sources; `cdc cache` prints the size of
each cache and `cdc cache clean` empties them.

## Consequences

Not recorded.
