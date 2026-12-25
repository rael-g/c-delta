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

From `samples/guide-libc/Program.csz`:

```csharp
using Std;
using Libc;

enum CountError { CannotOpen, ReadFailed }

[Import("stdio.h", Only = ["fopen", "fclose", "fgetc", "fputs", "ferror", "remove", "EOF"], Project = "Libc")]
static unsafe partial class C { }

static class Program
{
    static bool Save(CString path)
    {
        if (Api.Open(path, "wb") is not { } opened)
        {
            return false;
        }

        using Stream file = opened;
        return file.Write("one\ntwo\n") >= 0 && file.Write("three\n") >= 0;
    }

    static Result<int, CountError> CountLines(CString path)
    {
        if (Api.Open(path, "rb") is not { } opened)
        {
            return CountError.CannotOpen;
        }

        using Stream file = opened;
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
        Console.WriteLine($"saved {Save("lines.tmp")}");
        Console.WriteLine($"lines {CountLines("lines.tmp").Try()}");
        Console.WriteLine($"missing {CountLines("no-such-file.txt").IsError}");
        _ = Api.Remove("lines.tmp");
        return default;
    }
}
```

A projection reads the declarations and the facts the header does not state, which a short
annotation file supplies, one line per fact ([annotations.md](annotations.md) lists them all):

From `samples/guide-libc/libc.ann`:

```text
fopen ann.owned(release: fclose) ann.optional
fopen.0 ann.text
fopen.1 ann.text
fclose.0 ann.consumes
fputs.0 ann.text
ferror ann.bool
remove.0 ann.text
```

`fopen` returns a pointer the caller owns and ends with `fclose`, so it projects to an owner
struct that you dispose, or to nothing when it fails. The two texts are text, so a `string`
literal passes as it is, and `fclose` consumes its argument. `ferror` returns a boolean. A
parameter is keyed by its position, `fopen.0`, because parameter names belong to a header's
spelling: glibc writes `__stream`, another libc `stream`, and the manifest holds on both.

The projection policy, the choices no fact states, is a second small file:

From `samples/guide-libc/Libc.projection`:

```text
name ferror HasError
name FILE Stream
name fopen Open
name fgetc ReadByte
name fputs Write
```

It names the owner `Stream`, because `File` is the name of the std's own, and gives the
functions the names a CΔ reader expects. `fputs` takes the stream last in C, and still becomes
`file.Write(text)`: the receiver is the first parameter that points to an owner, wherever it
stands.

## What you get

The build writes the projected API as CΔ source and `cdc project --surface` records its
signatures in a file you commit, so a change to the header or to the annotations shows up as a
diff in review:

From `samples/guide-libc/Libc.surface`:

```text
class Api
  Eof = -1
  Open(CString filename, CString modes) -> Stream?
  Remove(CString filename) -> int
struct Stream
  Dispose() -> void
  HasError() -> bool
  ReadByte() -> int
  Write(CString s) -> int
```

No pointer appears: the only `unsafe` in the sample is the empty class that carries `[Import]`.
`Api.Open` gives a `Stream?`, `using` ends the stream on every path, and `CountLines` returns an error
value that names what went wrong, the same `Result` as the rest of the program.
`cdc project --check` fails the build when the surface drifts, and the guide's CI runs it.

Everything the projection cannot make safe is refused and left as the raw import, and each
refusal is a line of the surface, so nothing is lost and nothing is hidden. The same two files
project zlib, sqlite or Vulkan; libc is the smallest case.
