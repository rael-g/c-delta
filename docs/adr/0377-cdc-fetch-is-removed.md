# 377. cdc fetch is removed

Date: 2026-12-31

## Status

Accepted

Supersedes [242. cdc fetch](0242-cdc-fetch.md)

## Context

`cdc fetch` only downloaded the source references and printed nothing to use: `cdc add` computes the
hash and writes it, and every command that resolves a project downloads what is missing.

## Decision

The command `cdc fetch` is removed. The source references are downloaded by the SDK target
`CDeltaSources` before restore, and by `cdc build` and `cdc restore` themselves. A dependency is
updated with `cdc add <new-url> --name <name>`, which replaces the item of the same name, keeping the
rest of its metadata, its recipe among them.

## Consequences

What the SDK, the build of `cdc` and `CDelta.CMake` ran `cdc fetch` for, they run `cdc deps` for,
which downloads while it resolves the graph.
