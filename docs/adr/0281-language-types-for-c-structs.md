# 281. Language types for C structs

Date: 2026-12-07

## Status

Accepted

## Context

`ke_vec2` is a vector only to a language that has one: the IR and the annotations state what C says,
and a projection that prefers a type of its own language, such as a `Vector2` of the std, names it
with the option `type`.

## Decision

Which type of a language stands for a C struct is an option of that language's projection, not an
annotation. The imported struct stays the default, and the option is accepted only when the two
types are interchangeable byte for byte, checked field by field when the projection is made, so a
header that changes the struct breaks the build instead of the data. Each language's projection
carries its own `type` options.

## Consequences

Not recorded.
