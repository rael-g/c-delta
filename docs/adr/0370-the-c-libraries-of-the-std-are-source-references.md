# 370. The C libraries of the std are source references

Date: 2026-12-30

## Status

Accepted

## Context

The std carried the BearSSL sources in its own tree (D349), and the modules of M10 bring yyjson,
zlib and Expat. A copy of a library in the repository has no lock but the repository, hides which
release it is, and leaves unexercised the mechanism a CΔ package uses for the same need: a
`SourceReference` with its URL and the hash of its content.

## Decision

- The std names each C library it builds on as a `SourceReference` with `Url`, `Hash` and its
  recipe, as any package does; no library's sources are in the repository.
- The SDK carries the content of those references in a source cache of its own, addressed by hash
  as the user's is and read before it, so a build with the SDK never fetches what the std needs.
  It is `lib/sources/<hash>/` beside `lib/std`, and the SDK's build fills it with `cdc`'s own
  download for the std's project, from the URLs or from a cache already filled, as an offline build does.
- The std's C is compiled from that content with the std's units, under `CDelta.Std/<name>/`, and
  each license is published as `licenses/CDelta.Std/<name>/`. The std's references are its own: they
  are not dependencies of the project that uses the std and do not clash with one of the same name.

## Consequences

BearSSL leaves `lib/std/Crypto`. A new library of the std is one item and its recipe. Building the
SDK needs the network or a mirror; using it does not.
