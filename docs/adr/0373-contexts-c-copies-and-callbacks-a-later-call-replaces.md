# 373. Contexts C copies, and callbacks a later call replaces

Date: 2026-12-30

## Status

Accepted

## Context

Two lifetimes of a context had no name. A function that defers work, as `defer(callback, user_data,
user_data_size)`, copies the bytes of the context and later hands the copy to the callback, so the
caller's value need not outlive the call. A setter, as `set_log_callback(callback, user_data)`,
keeps the callback until it is called again, which replaces it, a null callback removing it; no
release function names that end.

## Decision

- `ann.context(scope: copied, size)`: C copies `size` bytes of the context, `size` a parameter,
  and hands the copy to the callback once. In CΔ the function takes the delegate of the callback
  (D371); the projection passes the address of its cell, on the caller's frame, and the cell's size
  for `size`, which leaves the signature, and the trampoline reads the delegate from the copy C
  hands it. The cell need not outlive the call, but the copy does, so a lambda passed to it
  captures nothing or one `Handle<T>`, as where C keeps the callback. In C# the context is the
  `nint` of a `GCHandle` of the delegate, copied as bytes and freed after the callback returns; in
  Zig, `value: anytype` copied by C and a `comptime` callback.
- `ann.context(scope: replaced)`: the callback is kept until the next call of the same function
  replaces it, and a null callback removes it. In CΔ the function takes `IAllocator allocator`
  first and the delegate of the callback, nullable, null passing a null callback and context; a
  lambda passed to it captures as where C keeps the callback (D371). The projection keeps the cell
  in the owner the call receives, or in a static of the function when it receives none, and frees
  the one it replaces after the call. In C# the projection
  keeps the delegate's `GCHandle` in a static of the function and frees the previous one after the
  call; in Zig, `?*T` with a `comptime` callback.

## Consequences

Deferred work and the log setters of each library are projected; the caller writes no raw pointer.
