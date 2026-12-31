# Annotations

A C header says the types and leaves the rest to its comments: who frees a pointer, which `int`
is a count, which is a status, how long a callback's context lives. An annotation states one of
those facts, so a projection can turn the declaration into spans, strings, results, owners and
interfaces in CΔ, C# and Zig. This page is the cheatsheet: the C you have, the annotation that
says what it means, and what each language gets. The reference of every annotation is the table of
[../compiler/ir.md](../compiler/ir.md#annotations), and the full rules of each form are in
[../compiler/projection.md](../compiler/projection.md#forms).

## Two ways to write one

In the header, as a doc tag: `@param[out]` and `@param[in,out]` give `ann.out` and `ann.inout`, as
many headers already write them, and `@ann name(arguments)` gives any other, on a function, a
type or a field in its own comment, and on a parameter as `@ann param: name(arguments)`.

From `samples/guide-annotations/shapes.h`, in part:

```c
/**
 * Parses a decimal number.
 * @param[out] value receives the number
 * @ann text: text
 */
sh_status sh_parse(const char *text, int *value);
```

In a manifest, a file beside the project, when the header is not yours to edit or the fact is on a
part a doc tag cannot reach, as the parameter of a slot: one declaration per line, its key and its
annotations, written with `ann.`.

From `samples/guide-annotations/shapes.ann`:

```text
sh_shape.rename.name ann.text
```

Only what the types do not say is annotated: `const` already says a pointer is read only.

## Cheatsheet

| The C | Annotation | CΔ | C# | Zig |
|---|---|---|---|---|
| a pointer the caller frees with `f` | `owned(release: f)` | an owner struct, `using` ends it | the same struct, `IDisposable` | `extern struct` with `deinit` |
| a pointer that may be null | `optional` | `T?` | `T?` | `?T` |
| a call that ends its argument | `consumes` | `Dispose`, or the method clears `Handle` | as CΔ | `self: *T`, set to `undefined` |
| an `int` return that is a status | `status(type: e, success: OK)` | `Result<T, EError>` | throws `EException` | `EError!T` |
| a pointer the callee writes | `@param[out]`, `out` | the value of the `Result`, or `out T` | the return, or `out T` | the return, or `*T` |
| a pointer the callee reads, then writes | `@param[in,out]`, `inout` | `ref T` | `ref T` | `*T` |
| a pointer and a count | `sequence(count: n)` | `Span<T>`, `ReadOnlySpan<T>` for `const` | as CΔ | `[]T`, `[]const T` |
| a buffer filled up to its capacity | `sequence(count: n, written: w)` | the span, returning the part filled | as CΔ | the slice, returning the part filled |
| a `char *` that is text | `text` | `string` returned, `CString` taken | `string` | `[:0]const u8` |
| a `char **` of texts with a count | `text(depth: 1) sequence(count: n)` | `Span<CString>` | `ReadOnlySpan<string>` | `[]const [:0]const u8` |
| an `int` that is a boolean | `bool` | `bool` | `bool` | `bool` |
| an `int` that holds an enum | `enum(type: e)` | that enum | that enum | that enum |
| an `int` of bit flags | `flags(type: e)` | a `[Flags]` enum | as CΔ | `packed struct` of `bool` fields |
| a value a caller rarely chooses | `default(value: v)` | a default argument | as CΔ | the parameter stays |
| a callback and its `void *` context, used during the call | `context(callback: f, index: i, scope: call)` | a delegate | a delegate | `context: anytype` and a `comptime` function |
| a callback whose return stops a walk | `stop(when: nonzero)` | the delegate returns `bool`, `true` to continue | as CΔ | as CΔ |
| a callback kept while an owner lives | `context(..., scope: owner)` | a delegate capturing nothing or a `Handle<T>`, in a cell from the allocator the call takes, freed by the owner | a delegate held by the owner | as `call`, kept alive by the caller |
| a callback kept until a release | `kept(release: f, key: k)`, `context(..., scope: kept)` | a delegate as for `owner`, its cell freed by the owner `k` names | a delegate freed at the release | as `call`, kept alive by the caller |
| work that calls back exactly once, also when cancelled | `context(..., scope: once, last: done)` | a delegate per callback as for `owner`, their cell freed after `done` returns | delegates freed after `done` returns | as `call`, kept alive by the caller |
| a struct of function pointers | `table(self: self)`, or `context`, `object` | `interface I<Name>`, implemented by a struct | `I<Name>`, implemented by a class | a struct with `implement(T)` |
| a `void *` of a type the caller chose | `typed` | `ref T`, generic over `T` | as CΔ | `*T`, `comptime T: type` |
| a value borrowed from another | `borrowed(scope: s, param: p)` | a view valid for `s` | a copy | a view |
| a child that must end before its parent | `parent(param: p)` | the child holds its parent | as CΔ | as CΔ |
| a struct whose first field is a tag of a chain | `chain(tag: t, next: n)`, `tag(value: v)` | the tag written for you | as CΔ | as CΔ |
| a field only the library reads | `hidden` | a private field | as CΔ | the raw field |

## A library, annotated

The sample `samples/guide-annotations` is a small C library of canvases and shapes, annotated in its
header, projected to the three languages and used from CΔ. The CI builds and runs it, and checks
that the C# and Zig below are what `cdc project` writes.

### An owner

`sh_canvas_new` gives a canvas the caller ends, and `sh_canvas_open` may give none.

From `samples/guide-annotations/shapes.h`, in part:

```c
/**
 * Makes a canvas the caller ends with sh_canvas_free.
 * @ann owned(release: sh_canvas_free)
 */
sh_canvas *sh_canvas_new(int width, int height);

/**
 * Ends a canvas.
 * @ann canvas: consumes
 */
void sh_canvas_free(sh_canvas *canvas);

/**
 * Opens a canvas by name, or gives null when there is none.
 * @ann owned(release: sh_canvas_free)
 * @ann optional
 * @ann name: text
 */
sh_canvas *sh_canvas_open(const char *name);
```

CΔ:

From `samples/guide-annotations/Shapes.surface`, in part:

```text
CanvasNew(int width, int height) -> Canvas
CanvasOpen(CString name) -> Canvas?
Dispose() -> void
```

C#:

From `samples/guide-annotations/csharp/Shapes.cs`, in part:

```csharp
public static Canvas CanvasNew(int width, int height)
public static Canvas? CanvasOpen(string name)
internal unsafe struct Canvas : IDisposable
```

Zig:

From `samples/guide-annotations/zig/shapes.zig`, in part:

```zig
pub const Canvas = extern struct
handle: *raw.sh_canvas,
pub fn deinit(self: *Canvas) void
pub fn canvasNew(width: c_int, height: c_int) Canvas
pub fn canvasOpen(name: [:0]const u8) ?Canvas
```

### A status and an output

`sh_status` is a status on every return of the enum, which its own tag says once. A function that
returns it and writes its result through a pointer becomes one `Result` in CΔ, a return that throws
`StatusException` in C#, and an error union in Zig.

From `samples/guide-annotations/shapes.h`, in part:

```c
/** @ann status(type: sh_status, success: SH_OK) */
typedef enum sh_status { SH_OK = 0, SH_EMPTY = 1, SH_BAD_TEXT = 2 } sh_status;

/**
 * The point nearest to the origin.
 * @param[out] nearest receives the point
 */
sh_status sh_canvas_nearest(const sh_canvas *canvas, sh_point *nearest);
```

From `samples/guide-annotations/shapes.h`, in part:

```c
/**
 * Parses a decimal number.
 * @param[out] value receives the number
 * @ann text: text
 */
sh_status sh_parse(const char *text, int *value);
```

CΔ:

From `samples/guide-annotations/Shapes.surface`, in part:

```text
Parse(CString text) -> Result<int, StatusError>
Nearest() -> Result<Point, StatusError>
```

C#:

From `samples/guide-annotations/csharp/Shapes.cs`, in part:

```csharp
public static int Parse(string text)
public Point Nearest()
```

Zig:

From `samples/guide-annotations/zig/shapes.zig`, in part:

```zig
pub fn nearest(self: Canvas) StatusError!Point
pub fn parse(text: [:0]const u8) StatusError!c_int
```

### Sequences, texts, booleans, enums, flags and defaults

From `samples/guide-annotations/shapes.h`, in part:

```c
/**
 * Adds points, styled.
 * @ann points: sequence(count: count)
 * @ann style: flags(type: sh_style)
 */
sh_status sh_canvas_add(sh_canvas *canvas, const sh_point *points, size_t count, int style);

/**
 * Writes the x of each point into xs, up to its capacity, and gives how many it wrote.
 * @ann xs: sequence(count: capacity)
 */
size_t sh_canvas_xs(const sh_canvas *canvas, int *xs, size_t capacity);

/**
 * The canvas's name, valid while the canvas lives.
 * @ann text
 */
const char *sh_canvas_name(const sh_canvas *canvas);

/**
 * Whether the canvas holds no point.
 * @ann bool
 */
int sh_canvas_empty(const sh_canvas *canvas);

/**
 * The kind of shape a name stands for.
 * @ann enum(type: sh_kind)
 * @ann name: text
 */
int sh_kind_of(const char *name);

/**
 * Scales a value.
 * @ann factor: default(value: 2)
 */
int sh_scale(int value, int factor);
```

CΔ:

From `samples/guide-annotations/Shapes.surface`, in part:

```text
KindOf(CString name) -> Kind
Scale(int value, int factor) -> int
Add(ReadOnlySpan<Point> points, Style style) -> Result<Void, StatusError>
IsEmpty() -> bool
Name() -> string
Xs(Span<int> xs) -> nuint
```

C#:

From `samples/guide-annotations/csharp/Shapes.cs`, in part:

```csharp
public static Kind KindOf(string name)
public static int Scale(int value, int factor = 2)
public void Add(ReadOnlySpan<Point> points, Style style)
public bool IsEmpty()
public string Name()
public nuint Xs(Span<int> xs)
```

Zig:

From `samples/guide-annotations/zig/shapes.zig`, in part:

```zig
pub fn add(self: Canvas, points: []const Point, style: Style) StatusError!void
pub fn isEmpty(self: Canvas) bool
pub fn name(self: Canvas) [:0]const u8
pub fn xs(self: Canvas, xs_: []c_int) usize
pub fn kindOf(name: [:0]const u8) Kind
pub fn scale(value: c_int, factor: c_int) c_int
```

The surface lists signatures without their defaults: in CΔ and C# `factor` is `int factor = 2`, and
Zig keeps the parameter, since Zig has no default arguments. `Xs` returns how many it wrote, since
the header gives that as the return; with `written` naming an output, the projection would return
the part of the span filled.

### A callback

From `samples/guide-annotations/shapes.h`, in part:

```c
/**
 * Calls visit for each point, until it returns nonzero.
 * @ann visit: stop(when: nonzero)
 * @ann context: context(callback: visit, index: 0, scope: call)
 */
void sh_canvas_each(const sh_canvas *canvas, int (*visit)(void *context, sh_point point),
                    void *context);
```

CΔ:

From `samples/guide-annotations/Shapes.surface`, in part:

```text
Each(EachVisit visit) -> void
delegate EachVisit
Invoke(Point point) -> bool
```

Zig:

From `samples/guide-annotations/zig/shapes.zig`, in part:

```zig
pub fn each(self: Canvas, context: anytype, comptime visit: fn (@TypeOf(context), point: Point) bool) void
```

In CΔ the callback is a lambda, `true` to go on and `false` to stop, as the C asks with a nonzero
return.

From `samples/guide-annotations/Program.csz`, in part:

```csharp
        int visited = 0;
        canvas.Each(point =>
        {
            visited++;
            return point.X != 3;
        });
```

### A table

A struct of function pointers is an interface, which C or the program implements.

From `samples/guide-annotations/shapes.h`, in part:

```c
/**
 * A shape, a table of function pointers that C or the program implements.
 * @ann table(self: self)
 */
typedef struct sh_shape {
    int (*area)(const struct sh_shape *self);
    sh_status (*rename)(struct sh_shape *self, const char *name);
} sh_shape;
```

The parameter `name` of the slot `rename` is text, which the manifest says.

From `samples/guide-annotations/Program.csz`, in part:

```csharp
struct Square : IShape
{
    public int Side;

    public int Area() => Side * Side;

    public Result<Void, StatusError> Rename(CString name) => default;
}
```

C# derives from the projected base class.

From `samples/guide-annotations/csharp/Shapes.cs`, in part:

```csharp
internal abstract unsafe class ShapeBase : IShape, IDisposable
public abstract int Area();
public abstract void Rename(string name);
```

Zig builds the table of a type at compile time.

From `samples/guide-annotations/zig/shapes.zig`, in part:

```zig
pub const Shape = struct
pub fn implement(comptime T: type) *const raw.sh_shape
```

What the program prints.

From `samples/guide-annotations/expected.txt`:

```text
name square empty True
nearest 1,1
xs 2 first 3
visited 1
parsed 42 bad True
kind Circle scaled 10
missing True
area 13
```
