# C libraries

CΔ reads C headers, so any C library is callable with no binding to write. The raw import is
what C gives you: pointers, counts, status codes and a `free` to remember. A projection turns the
part of it you use into CΔ: spans, strings, `Result`, and an owner you dispose.

In C a library call is a chain of checks and a cleanup you must not forget.

```c
FILE *file = fopen(path, "rb");
if (file == NULL) return -1;
int next;
while ((next = fgetc(file)) != EOF) { /* ... */ }
int failed = ferror(file);
fclose(file);
```

## Import the part you need

`[Import]` names the header and the declarations to take; `Project` asks for the idiomatic
form in a namespace of that name.

From `samples/guide-libc/Program.cs`:

```csharp
using Std;
using Libc;

enum CountError { CannotOpen, ReadFailed }

[Import("stdio.h", Only = ["fopen", "fclose", "fgetc", "ferror", "EOF"], Project = "Libc")]
static unsafe partial class C { }

static class Program
{
    static Result<int, CountError> CountLines(CString path)
    {
        if (Api.Open(path, "rb") is not { } opened)
        {
            return CountError.CannotOpen;
        }

        Stream file = opened;
        Defer(() => file.Dispose());
        int lines = 0;
        int next;
        while ((next = file.ReadByte()) != Api.Eof)
        {
            if (next == '\n')
            {
                lines++;
            }
        }

        if (file.HasError())
        {
            return CountError.ReadFailed;
        }

        return lines;
    }

    static Result Main()
    {
        Console.WriteLine($"lines {CountLines("three-lines.txt").Try()}").Try();
        Console.WriteLine($"missing {CountLines("no-such-file.txt").IsError}").Try();
        return default;
    }
}
```

A projection reads the declarations and the facts the header does not state, which a short
annotation file supplies, one line per fact:

From `samples/guide-libc/libc.ann`:

```text
fopen ann.owned(release: fclose) ann.optional
fopen.__filename ann.text
fopen.__modes ann.text
fclose.__stream ann.consumes
ferror ann.bool
```

`fopen` returns a pointer the caller owns and ends with `fclose`, so it projects to an owner
struct that you dispose, or to nothing when it fails. The two texts are text, so a `string`
literal passes as it is, and `fclose` consumes its argument. `ferror` returns a boolean. The
parameter names are the header's own, which on this system start with underscores.

The projection policy, the choices no fact states, is a second small file:

From `samples/guide-libc/Libc.projection`:

```text
name ferror HasError
name FILE Stream
name fopen Open
name fgetc ReadByte
```

It names the owner `Stream`, because `File` is the name of the std's own, and gives the
functions the names a CΔ reader expects.

## What you get

The build writes the projected API as CΔ source and `cdc project --surface` records its
signatures in a file you commit, so a change to the header or to the annotations shows up as a
diff in review:

From `samples/guide-libc/Libc.surface`:

```text
class Api
  Eof = -1
  Open(CString filename, CString modes) -> Stream?
struct Stream
  Dispose() -> void
  HasError() -> bool
  ReadByte() -> int
```

No pointer appears: the only `unsafe` in the sample is the empty class that carries `[Import]`.
`Api.Open` gives a `Stream?`, the caller disposes the stream, and `CountLines` returns an error
value that names what went wrong, the same `Result` as the rest of the program.
`cdc project --check` fails the build when the surface drifts, and the guide's CI runs it.

Everything the projection cannot make safe is refused and left as the raw import, and each
refusal is a line of the surface, so nothing is lost and nothing is hidden. The same two files
project zlib, sqlite or Vulkan; libc is the smallest case.
