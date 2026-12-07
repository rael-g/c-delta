using System.Runtime.CompilerServices;
using System.Text;

namespace Std;

/// <summary>A growable text buffer over an allocator; it is a writer and must be disposed.</summary>
public unsafe struct StringBuilder : IWriter, IDisposable
{
    /// <summary>State of the implementation; not part of the contract.</summary>
    public IAllocator _allocator;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public Span<byte> _bytes;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public int _length;

    private const int LongestRune = 4;
    private const int ContinuationMask = 0xC0;
    private const int ContinuationTag = 0x80;

    /// <summary>Makes an empty builder that allocates from <c>allocator</c>.</summary>
    public StringBuilder(IAllocator allocator)
    {
        _allocator = allocator;
        _bytes = default;
        _length = 0;
    }

    /// <summary>Returns the length of the text in bytes.</summary>
    public readonly int Length() => _length;

    /// <summary>Returns the number of bytes held before the builder grows.</summary>
    public readonly int Capacity() => _bytes.Length;

    /// <summary>Returns the text as a view, valid until the next change.</summary>
    public readonly string AsString() => Utf8.Trusted(_bytes.Slice(0, _length));

    /// <summary>Reserves room for <c>capacity</c> bytes and returns the capacity reached, or <c>OutOfMemory</c>.</summary>
    public Result<int, AllocError> EnsureCapacity(int capacity)
    {
        if (capacity > _bytes.Length)
        {
            if (!Mem.AllocSpan<byte>(_allocator, capacity).TryGet(out Span<byte> grown, out AllocError error))
            {
                return error;
            }

            Mem.Copy<byte>(_bytes.Slice(0, _length), grown.Slice(0, _length));
            Mem.FreeSpan<byte>(_allocator, _bytes);
            _bytes = grown;
        }

        return _bytes.Length;
    }

    /// <summary>Appends <c>value</c>; panics when memory runs out.</summary>
    [AllocationPanic]
    public void Append(string value)
    {
        if (!Splice(_length, 0, value))
        {
            Storage.OutOfMemory();
        }
    }

    /// <summary>Appends <c>value</c> as UTF-8; panics when memory runs out.</summary>
    [AllocationPanic]
    public void Append(Rune value)
    {
        byte* encoded = stackalloc byte[LongestRune];
        int width = Utf8.Encode(value.Value, encoded);
        if (!Splice(_length, 0, new ReadOnlySpan<byte>(encoded, width)))
        {
            Storage.OutOfMemory();
        }
    }

    /// <summary>Appends an interpolated string; panics when memory runs out or a formatter fails.</summary>
    [AllocationPanic]
    public void Append([InterpolatedStringHandlerArgument("")] ref AppendInterpolatedStringHandler handler)
    {
        Result written = handler.Finish();
        if (written.IsError)
        {
            if (Mem.Eql<byte>(written.Error.Name, "OutOfMemory"u8))
            {
                Storage.OutOfMemory();
            }

            throw Panic(written.Error.Name);
        }
    }

    /// <summary>Appends a newline; panics when memory runs out.</summary>
    [AllocationPanic]
    public void AppendLine() => Append("\n");

    /// <summary>Appends <c>value</c> and a newline; panics when memory runs out.</summary>
    [AllocationPanic]
    public void AppendLine(string value)
    {
        Append(value);
        AppendLine();
    }

    /// <summary>Inserts <c>value</c> at the byte offset <c>index</c>; panics when memory runs out.</summary>
    [AllocationPanic]
    public void Insert(int index, string value)
    {
        RequireBoundary(index);
        if (!Splice(index, 0, value))
        {
            Storage.OutOfMemory();
        }
    }

    /// <summary>Replaces every occurrence of <c>oldValue</c> with <c>newValue</c>; panics when memory runs out.</summary>
    [AllocationPanic]
    public void Replace(string oldValue, string newValue)
    {
        ReadOnlySpan<byte> wanted = oldValue;
        ReadOnlySpan<byte> replacement = newValue;
        if (wanted.Length == 0)
        {
            Defect.Illegal("the replaced string is empty"u8);
        }

        ReadOnlySpan<byte> text = _bytes.Slice(0, _length);
        int found = 0;
        for (int at = text.IndexOf(wanted); at >= 0; found++)
        {
            int after = at + wanted.Length;
            int next = text.Slice(after).IndexOf(wanted);
            at = next < 0 ? -1 : after + next;
        }

        if (found == 0)
        {
            return;
        }

        int length = checked(_length + found * (replacement.Length - wanted.Length));
        int capacity = length > _bytes.Length ? Storage.Grown(_bytes.Length, length) : _bytes.Length;
        if (!Mem.AllocSpan<byte>(_allocator, capacity).TryGet(out Span<byte> result, out _))
        {
            Storage.OutOfMemory();
        }

        int read = 0;
        int written = 0;
        for (int i = 0; i < found; i++)
        {
            int skipped = text.Slice(read).IndexOf(wanted);
            Mem.Copy<byte>(text.Slice(read, skipped), result.Slice(written, skipped));
            written += skipped;
            Mem.Copy<byte>(replacement, result.Slice(written, replacement.Length));
            written += replacement.Length;
            read += skipped + wanted.Length;
        }

        Mem.Copy<byte>(text.Slice(read), result.Slice(written, _length - read));
        Mem.FreeSpan<byte>(_allocator, _bytes);
        _bytes = result;
        _length = length;
    }

    /// <summary>Removes <c>length</c> bytes from <c>startIndex</c>.</summary>
    public void Remove(int startIndex, int length)
    {
        if (length < 0 || startIndex < 0 || length > _length - startIndex)
        {
            Defect.Illegal("index out of bounds"u8);
        }

        RequireBoundary(startIndex);
        RequireBoundary(startIndex + length);
        for (int i = startIndex; i < _length - length; i++)
        {
            _bytes[i] = _bytes[i + length];
        }

        _length -= length;
    }

    /// <summary>Removes the text and keeps the memory.</summary>
    public void Clear()
    {
        _length = 0;
    }

    /// <summary>Appends <c>buffer</c>, or returns <c>OutOfMemory</c>.</summary>
    public Result Write(ReadOnlySpan<byte> buffer)
    {
        if (!Splice(_length, 0, buffer))
        {
            return Fail(AllocError.OutOfMemory);
        }

        return default;
    }

    /// <summary>Does nothing; the builder holds its text.</summary>
    public Result Flush() => default;

    /// <summary>Gives the memory back to the allocator.</summary>
    public void Dispose()
    {
        Mem.FreeSpan<byte>(_allocator, _bytes);
        _bytes = default;
        _length = 0;
    }

    /// <summary>The handler that formats an interpolated string into a builder.</summary>
    [InterpolatedStringHandler]
    public struct AppendInterpolatedStringHandler
    {
        /// <summary>State of the implementation; not part of the contract.</summary>
        public _FmtSink _sink;

        /// <summary>Makes a handler that appends to <c>stringBuilder</c>.</summary>
        public AppendInterpolatedStringHandler(int literalLength, int formattedCount, in StringBuilder stringBuilder)
        {
            _sink = _FmtSink.ToWriter(Interface<IWriter>.Of(ref Unsafe.AsRef(in stringBuilder)));
        }

        /// <summary>Appends the literal <c>value</c>; returns false once a write has failed.</summary>
        public bool AppendLiteral(string value)
        {
            _sink.Append(value);
            return Written();
        }

        /// <summary>Appends <c>value</c> formatted without specifier; returns false once a write has failed.</summary>
        [CompileErrorAtCaller]
        public bool AppendFormatted<T>(T value)
        {
            Values.Append(ref _sink, value, 0, ""u8);
            return Written();
        }

        /// <summary>Appends <c>value</c> formatted with the constant specifier <c>format</c>; returns false once a write has failed.</summary>
        [CompileErrorAtCaller]
        public bool AppendFormatted<T>(T value, [Comptime] ReadOnlySpan<byte> format)
        {
            Values.Append(ref _sink, value, 0, format);
            return Written();
        }

        /// <summary>Appends <c>value</c> padded with spaces to <c>alignment</c> characters, on the left when positive and on the right when negative; returns false once a write has failed.</summary>
        [CompileErrorAtCaller]
        public bool AppendFormatted<T>(T value, int alignment)
        {
            Values.Append(ref _sink, value, alignment, ""u8);
            return Written();
        }

        /// <summary>Appends <c>value</c> formatted with the constant specifier <c>format</c> and padded to <c>alignment</c>; returns false once a write has failed.</summary>
        [CompileErrorAtCaller]
        public bool AppendFormatted<T>(T value, int alignment, [Comptime] ReadOnlySpan<byte> format)
        {
            Values.Append(ref _sink, value, alignment, format);
            return Written();
        }

        /// <summary>Writes what is left to the builder and returns the first error.</summary>
        public Result Finish() => _sink.Finish();

        private bool Written()
        {
            return !_sink.Finish().IsError;
        }
    }

    private readonly void RequireBoundary(int index)
    {
        if (index < 0 || index > _length || (index < _length && (_bytes[index] & ContinuationMask) == ContinuationTag))
        {
            Defect.Illegal("index out of bounds"u8);
        }
    }

    private readonly bool Aliases(ReadOnlySpan<byte> added)
    {
        if (added.Length == 0)
        {
            return false;
        }

        fixed (byte* source = added)
        {
            fixed (byte* own = _bytes)
            {
                for (int i = 0; i < _bytes.Length; i++)
                {
                    if (own + i == source)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private bool Splice(int at, int removed, ReadOnlySpan<byte> added)
    {
        int length = checked(_length - removed + added.Length);
        if (length > _bytes.Length || (at < _length && Aliases(added)))
        {
            int capacity = length > _bytes.Length ? Storage.Grown(_bytes.Length, length) : _bytes.Length;
            if (!Mem.AllocSpan<byte>(_allocator, capacity).TryGet(out Span<byte> moved, out _))
            {
                return false;
            }

            Mem.Copy<byte>(_bytes.Slice(0, at), moved.Slice(0, at));
            Mem.Copy<byte>(added, moved.Slice(at, added.Length));
            Mem.Copy<byte>(_bytes.Slice(at + removed, _length - at - removed), moved.Slice(at + added.Length, _length - at - removed));
            Mem.FreeSpan<byte>(_allocator, _bytes);
            _bytes = moved;
        }
        else
        {
            for (int i = _length - 1; i >= at + removed; i--)
            {
                _bytes[i + added.Length - removed] = _bytes[i];
            }

            Mem.Copy<byte>(added, _bytes.Slice(at, added.Length));
        }

        _length = length;
        return true;
    }
}

static unsafe class StringBuilderTests
{
    private const int Room = 8192;

    [Test]
    static Result NewBuilderIsEmpty()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        Assert.Equal(0, builder.Length()).Try();
        Assert.Equal(0, builder.Capacity()).Try();
        Assert.Equal("", builder.AsString()).Try();
        builder.Dispose();
        return Assert.Equal(0, backing.Allocations);
    }

    [Test]
    static Result AppendAddsTextAndGrows()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        builder.Append("hello");
        builder.Append(", ");
        builder.Append("world");
        Assert.Equal("hello, world", builder.AsString()).Try();
        Assert.Equal(12, builder.Length()).Try();
        Assert.True(builder.Capacity() >= 12).Try();
        builder.Dispose();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result AppendRuneEncodesUtf8()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        foreach (Rune rune in "a\u00e9\u4e16\U0001F600".EnumerateRunes())
        {
            builder.Append(rune);
        }
        Assert.Equal("aé世\U0001F600", builder.AsString()).Try();
        Assert.Equal(1 + 2 + 3 + 4, builder.Length()).Try();
        builder.Dispose();
        return default;
    }

    [Test]
    static Result AppendInterpolatedFormatsValues()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        int value = 42;
        builder.Append($"n={value} s={"x"} [{7,4}]");
        Assert.Equal("n=42 s=x [   7]", builder.AsString()).Try();
        builder.Dispose();
        return default;
    }

    [Test]
    static Result AppendLineAppendsANewline()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        builder.AppendLine("a");
        builder.AppendLine();
        builder.AppendLine("b");
        Assert.Equal("a\n\nb\n", builder.AsString()).Try();
        builder.Dispose();
        return default;
    }

    [Test]
    static Result InsertPlacesTextAtAByteOffset()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        builder.Append("ad");
        builder.Insert(1, "bc");
        builder.Insert(0, ">");
        builder.Insert(builder.Length(), "<");
        Assert.Equal(">abcd<", builder.AsString()).Try();
        builder.Dispose();
        return default;
    }

    [Test]
    static Result ReplaceSubstitutesEveryOccurrence()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        builder.Append("a-b-c");
        builder.Replace("-", "--");
        Assert.Equal("a--b--c", builder.AsString()).Try();
        builder.Replace("--", "");
        Assert.Equal("abc", builder.AsString()).Try();
        builder.Replace("x", "y");
        Assert.Equal("abc", builder.AsString()).Try();
        builder.Replace("abc", "z");
        Assert.Equal("z", builder.AsString()).Try();
        builder.Dispose();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result ReplaceHandlesOverlappingCandidatesLeftToRight()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        builder.Append("aaaa");
        builder.Replace("aa", "b");
        Assert.Equal("bb", builder.AsString()).Try();
        builder.Dispose();
        return default;
    }

    [Test]
    static Result RemoveDeletesABytesRange()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        builder.Append("abcdef");
        builder.Remove(1, 2);
        Assert.Equal("adef", builder.AsString()).Try();
        builder.Remove(0, 0);
        builder.Remove(2, 2);
        Assert.Equal("ad", builder.AsString()).Try();
        builder.Dispose();
        return default;
    }

    [Test]
    static Result ClearKeepsTheMemory()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        builder.Append("abcdef");
        int capacity = builder.Capacity();
        builder.Clear();
        Assert.Equal(0, builder.Length()).Try();
        Assert.Equal(capacity, builder.Capacity()).Try();
        builder.Append("x");
        Assert.Equal("x", builder.AsString()).Try();
        builder.Dispose();
        return default;
    }

    [Test]
    static Result EnsureCapacityReservesAndKeepsTheText()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        builder.Append("abc");
        Assert.True(Assert.Ok(builder.EnsureCapacity(100)).Try() >= 100).Try();
        Assert.Equal("abc", builder.AsString()).Try();
        int before = backing.Allocations;
        builder.EnsureCapacity(50).Try();
        Assert.Equal(before, backing.Allocations).Try();
        builder.Dispose();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result EnsureCapacityReportsOutOfMemory()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        builder.Append("abc");
        backing.FailAfter = backing.Allocations;
        Assert.Error(AllocError.OutOfMemory, builder.EnsureCapacity(1000)).Try();
        Assert.Equal("abc", builder.AsString()).Try();
        builder.Dispose();
        return default;
    }

    [Test]
    static Result WriteAppendsBytesAndReportsOutOfMemory()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        Assert.Ok(builder.Write("ab"u8)).Try();
        Assert.Ok(builder.Write("cd"u8)).Try();
        Assert.Ok(builder.Flush()).Try();
        Assert.Equal("abcd", builder.AsString()).Try();
        backing.FailAfter = backing.Allocations;
        Assert.Error(Fail(AllocError.OutOfMemory), builder.Write(new ReadOnlySpan<byte>(storage, Room - 1))).Try();
        Assert.Equal("abcd", builder.AsString()).Try();
        builder.Dispose();
        return default;
    }

    [Test]
    static Result DisposeGivesTheMemoryBack()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        builder.Append("abc");
        builder.Dispose();
        Assert.Equal(0, backing.Live).Try();
        return Assert.Equal(0, builder.Length());
    }

    [Test(Panics = "the replaced string is empty")]
    static void ReplaceOfAnEmptyStringPanics()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        builder.Append("abc");
        builder.Replace("", "x");
    }

    [Test(Panics = "index out of bounds")]
    static void RemovePastTheLengthPanics()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        builder.Append("abc");
        builder.Remove(2, 2);
    }

    [Test(Panics = "index out of bounds")]
    static void InsertPastTheLengthPanics()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        builder.Append("abc");
        builder.Insert(4, "x");
    }

    [Test(Panics = "out of memory")]
    static void AppendPanicsWhenMemoryRunsOut()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        backing.FailAfter = 0;
        var builder = new StringBuilder(Interface<IAllocator>.Of(ref backing));
        builder.Append("abc");
    }
}
