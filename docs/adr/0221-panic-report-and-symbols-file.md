# 221. Panic report and symbols file

Date: 2026-12-04

## Status

Accepted

## Context

A program far from its host sends its frames home, so the block it writes must be what the default
handler writes, which needs the build identifier at run time and an exact spelling of it and of the
offsets.

## Decision

A panic report is plain text a handler can reproduce, and the symbols file is versioned and tab
separated. The symbols file starts with its own version so that `cdc` can refuse a file of another
version, and puts the IR name last since only it holds spaces.

## Consequences

Not recorded.
