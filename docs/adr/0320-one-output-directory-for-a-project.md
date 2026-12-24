# 320. One output directory for a project

Date: 2026-12-17

## Status

Accepted

Amended by [345. The C API, evaluation, fetch, archives and bootstrap of M10](0345-the-c-api-evaluation-fetch-archives-and-bootstrap-of-m10.md)

## Context

Outputs and intermediate files go under each project, and caches under the user's cache directory,
which suits a single project but scatters a large tree: a repository of many packages that wants one
directory it can delete, as an engine does with `build/`, had to fight its tools to get it.

## Decision

A project can keep everything `cdc` writes under one directory of its own. MSBuild already gathers
outputs and intermediates with `UseArtifactsOutput` and `ArtifactsPath`, and NuGet's packages with
`RestorePackagesPath`; `cdc` honours both and adds `CDeltaCacheDir`, which moves every cache of the
user's directory, `zig`'s global cache included.

## Consequences

Set in a `Directory.Build.props` at the root, the three put everything `cdc` writes for that tree
under one directory, and the variable `CDELTA_CACHE_DIR` does the same for a build with no project.
