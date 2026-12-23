# 255. Strict C

Date: 2026-12-05

## Status

Accepted

## Context

Clang's sanitizers cover GCC's and add the check of calls through a function pointer of another
type, so a second sanitized build would only cost time. Turning the checks fully on found backend
defects, not defects of the check: functions called through pointers of another type in `dyn`,
allocators and closures, a zero offset added to the null pointer of an empty slice, and `__int128`
rejected by `-pedantic`.

## Decision

Strict C is one Clang build under ASan and UBSan, with the function sanitizer, and a GCC syntax
check, both with `-Werror`. The backend calls only functions of the pointer's exact type, never
offsets a null pointer, and names extension types through `__extension__` typedefs.

## Consequences

Not recorded.
