# 200. Properties as methods in the std

Date: 2026-12-04

## Status

Superseded by [379. Properties as in C#](0379-properties-as-in-c.md)

## Context

Properties stay out of the language because they make syntax call code (D004), and the std gets no
exemption. A public field would let a program write a value its type maintains, such as the count of
a `DebugAllocator`, and a choice per member would make every port a design question.

## Decision

The std turns a .NET property into a parameterless method of the same name.

## Consequences

A method keeps the .NET name and shows the call, and a C# reader who writes `list.Count` gets a
compile error, never another meaning.
