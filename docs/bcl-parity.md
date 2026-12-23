# Parity with the BCL

What a C# programmer reaches for in the BCL, and where CΔ answers it. The packages outside the BCL
are in [packages-parity.md](packages-parity.md), and the bindings of native libraries in
[projections-parity.md](projections-parity.md). A row is in the document of the level that
answers it in the end. The answer is one of:

- **std**: a module of [std.md](std.md), with the BCL's names where it keeps their meaning (D149);
- **language**: a construct or comptime replaces the library;
- **package**: an official package of [packages-parity.md](packages-parity.md) (D173);
- **projection**: a projection of a C library that does the same job, from the projection
  monorepo ([projections-parity.md](projections-parity.md)); the row is filled partially, until
  the std or an official package answers it, which may build on the same projection;
- **open**: not decided; the candidates are where the decision starts.

A gap is closed first by a projection (D147, D190): where a C library does the job, generating its
projection takes no design, so the row is filled partially at once, and the std or an official
package takes it over later. An area this document lacks is a gap to add here, not a limit.

## Base library

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| `Span<T>`, `Memory<T>`, `MemoryExtensions` | `Span<T>`, `Std.Mem` | std | builtins |
| `Array.Sort`, `BinarySearch` on spans | `Sort`, `BinarySearch` of `Std.Mem` | std | CΔ, generic over `IComparer<T>` |
| `Reverse` on spans | | open | CΔ |
| `List<T>`, `Dictionary`, `HashSet`, `Queue`, `Stack` | `Std.Collections` | std | CΔ |
| `SortedDictionary`, `SortedSet`, `PriorityQueue`, `LinkedList`, `BitArray`, a deque | | open | CΔ |
| `FrozenDictionary`, `FrozenSet` | | open | CΔ, a perfect hash built at comptime |
| `ImmutableArray`, immutable collections | | open | CΔ |
| `ArrayPool`, `ObjectPool` | `Pool<T>`, `ObjectPool<T>` | std | CΔ |
| LINQ | `Std.Linq` | std | CΔ |
| reflection, `Activator` | comptime `TypeInfo` (D176) | language | |
| source generators | compilation hooks (D245) | language | |
| `Convert` (Base64, hex), `BinaryPrimitives`, `BitConverter` | | open | CΔ |
| `Guid`, `Uri`, `Version` | | open | CΔ |
| `Console` (lines, keys, colors, size, redirection) | `Print` only | open | CΔ over termios and the Win32 console |
| `Environment`, `Process`, exit codes | `Std.Process` | std | libc, Win32 |
| `PosixSignalRegistration`, Ctrl+C | | open | libc, Win32 |
| `NativeLibrary.Load` | `Std.NativeLibrary` | std | `dlopen`, `LoadLibrary` |

## Text

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| `string`, `StringBuilder`, `Rune` | UTF-8 `string`, `Std.Text` | std | CΔ |
| interpolation, `string.Format`, `ToString(format)` | `Std.Fmt`: `string.Format` over a buffer or an allocator with an interpolated string, other text through a formatter (`IFormattable`), specifiers checked at comptime | std | CΔ |
| `int.Parse` and the other numbers | `Std.Text` | std | CΔ |
| `Encoding` (UTF-16, Latin-1) | | open | CΔ; UTF-16 is needed by the wide Win32 API |
| `Regex` | `Std.Regex` | std | PCRE2 |
| normalization, case folding | `CDelta.Native.Utf8proc` | projection | utf8proc |
| `CultureInfo`, collation, formatting by locale | `CDelta.Native.Icu` | projection | ICU, whose memory hook is global |
| `System.Text.Json` | `Std.Json` | std | yyjson |
| `System.Xml` | `CDelta.Native.Expat` | projection | expat, which takes an allocator per parser; writing in CΔ |

## Numbers

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| `Math`, `MathF`, checked arithmetic | corelib `Math` and `MathF`; `checked(...)`; `Checked` of `Std.Math` for overflow as a value | language and std | libm, builtins |
| generic math (`INumber<T>`) | static abstract members (D153) | language | |
| `Random` | `Std.Random` | std | CΔ |
| `Vector2`, `Vector3`, `Vector4`, `Matrix4x4`, `Quaternion`, `Plane` | | open | CΔ |
| `Vector<T>`, `Vector128<T>` and the intrinsics | SIMD vectors, later | std | CΔ |
| `BigInteger` | `CDelta.Native.LibTomMath` | projection | libtommath |
| `Complex`, `Half`, `decimal` | | open | CΔ |

## Time

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| `DateTime` (UTC), `TimeSpan`, `Stopwatch` | `Std.Time` | std | `clock_gettime`, Win32 |
| `TimeZoneInfo`, `DateTimeOffset`, `DateOnly`, `TimeOnly`, ISO 8601 | | open | the system zoneinfo on Unix, the Win32 API |
| `Timer`, `PeriodicTimer` | `Std.Threading.Tasks.Timer` | std | CΔ |

## Files and I/O

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| `File`, `Directory`, `Path`, `Stream` | `Std.Fs`, `Std.Io` | std | libc, Win32 |
| `MemoryMappedFile` | | open | `mmap`, `CreateFileMapping` |
| pipes, temporary files | | open | libc, Win32 |
| `FileSystemWatcher` | | open | inotify, `ReadDirectoryChangesW`, FSEvents |
| `System.IO.Compression` | `Std.Compress` | std | zlib, zstd |

## Concurrency

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| `Thread`, locks, `Interlocked`, events | `Std.Threading` | std | OS |
| `Task`, `Parallel`, `async` | `IIo`, `Task<T>` (D152) | std | CΔ |
| `Channel<T>`, concurrent collections | `Std.Threading.Channels`, `Std.Collections.Concurrent` | std | CΔ |

## Networking and security

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| `Socket`, `Dns`, `IPAddress`, `SslStream` | `Std.Net` | std | sockets, Winsock, BearSSL |
| `HttpClient` | `CDelta.Native.Curl` | projection | curl, whose memory hook is global; later HTTP/1.1 in CΔ over `Std.Net` |
| `ClientWebSocket` | | open | CΔ over `Std.Net` |
| hashes, HMAC, ChaCha20-Poly1305, X25519, Ed25519 | `Std.Crypto` | std | BearSSL, Monocypher |
| AES-GCM, RSA, ECDSA, X.509 validation, Argon2, PBKDF2 | `CDelta.Native.BearSsl`, `CDelta.Native.Monocypher` | projection | BearSSL, Monocypher |

## Diagnostics and testing

| .NET | CΔ | Answer | Basis or candidates |
|---|---|---|---|
| `Debug`, `Trace`, stack traces | `Std.Debug`, error return traces | std | libc |
| the error return trace as data, for a logger to format | `PrintErrorTrace()` writes it only | open | CΔ, entries of file and line |
| metrics, `EventSource`, tracing | | open | an official package |
| xUnit, NUnit | `[Test]`, `[Theory]`, `Std.Testing.Assert` | std | CΔ |
| BenchmarkDotNet | | open | `[Benchmark]` in `cdc test` |
