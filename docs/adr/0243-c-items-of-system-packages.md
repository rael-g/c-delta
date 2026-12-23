# 243. C items of System packages

Date: 2026-12-04

## Status

Accepted

## Context

Its include directories and defines describe how its own sources build; the system's library was
built with its own, which its `pkg-config` file publishes, and mixing the two can read a struct as
another version declares it.

## Decision

A package linked as `System` keeps none of its C items, and `pkg-config` gives all of its C.

## Consequences

Not recorded.
