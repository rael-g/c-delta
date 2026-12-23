# 292. Error conditions

Date: 2026-12-08

## Status

Accepted

## Context

The std's tests under Windows showed it answering `AccessDenied` where POSIX answers `IsDirectory`,
for opening a directory as a file, and `InvalidName` where POSIX answers `NotDirectory`, for
enumerating a file as a directory. Code written once would have to know each OS's answer, which is
what the std is there to hide.

## Decision

An error names the condition, not what the OS said. On the error path only, where it costs nothing
to the call that succeeds, the std asks the file system what the path is and reports the member that
names the condition, the same on every OS; a test of each such case runs on every target.

## Consequences

Not recorded.
