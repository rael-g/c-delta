# 222. Building cdc from source

Date: 2026-12-04

## Status

Accepted

Amended by [345. The C API, evaluation, fetch, archives and bootstrap of the native cdc](0345-the-c-api-evaluation-fetch-archives-and-bootstrap-of-the-native-cdc.md)

## Context

Self-hosting makes `cdelta-core` need a compiler of CΔ to build, and someone who rebuilds their
programs from source should not have to trust a binary of ours for it. The host stays .NET, which
every package manager carries and distributions already build from source, so only the CΔ part needs
a bootstrap, and generated C is the form any C compiler reads.

## Decision

`cdc` builds from source with a .NET SDK and a C compiler, from bootstrap C in each release's source
archive. It goes in the release archive and not in the repository, so history holds sources only,
one file per tier 1 target because the C resolves the target at comptime, and CI proves that it
regenerates itself, so anyone can check it against its source. `cdc` does not fetch .NET itself:
without the host it cannot run, and installing an SDK is the package manager's job.

## Consequences

Not recorded.
