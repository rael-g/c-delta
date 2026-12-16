using System.Collections.Generic;

namespace Std;

/// <summary>Operations on memory and spans.</summary>
public static class Mem
{
    private const int Absent = -1;

    /// <summary>Returns whether the spans have the same length and equal elements by the std's equality.</summary>
    public static bool Eql<T>(ReadOnlySpan<T> a, ReadOnlySpan<T> b)
    {
        if (a.Length != b.Length)
        {
            return false;
        }

        for (int i = 0; i < a.Length; i++)
        {
            if (!EqualityComparer<T>.Default.Equals(a[i], b[i]))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Returns the index of the first <c>value</c>, or -1.</summary>
    public static int IndexOf<T>(this ReadOnlySpan<T> span, T value)
    {
        for (int i = 0; i < span.Length; i++)
        {
            if (EqualityComparer<T>.Default.Equals(span[i], value))
            {
                return i;
            }
        }

        return Absent;
    }

    /// <summary>Returns the index of the first occurrence of <c>value</c>, or -1.</summary>
    public static int IndexOf<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value)
    {
        for (int i = 0; i <= span.Length - value.Length; i++)
        {
            if (Eql(span.Slice(i, value.Length), value))
            {
                return i;
            }
        }

        return Absent;
    }

    /// <summary>Returns the index of the last <c>value</c>, or -1.</summary>
    public static int LastIndexOf<T>(this ReadOnlySpan<T> span, T value)
    {
        for (int i = span.Length - 1; i >= 0; i--)
        {
            if (EqualityComparer<T>.Default.Equals(span[i], value))
            {
                return i;
            }
        }

        return Absent;
    }

    /// <summary>Returns the index of the last occurrence of <c>value</c>, or -1.</summary>
    public static int LastIndexOf<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value)
    {
        for (int i = span.Length - value.Length; i >= 0; i--)
        {
            if (Eql(span.Slice(i, value.Length), value))
            {
                return i;
            }
        }

        return Absent;
    }

    /// <summary>Returns whether <c>span</c> begins with <c>value</c>.</summary>
    public static bool StartsWith<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value) =>
        value.Length <= span.Length && Eql(span.Slice(0, value.Length), value);

    /// <summary>Returns whether <c>span</c> ends with <c>value</c>.</summary>
    public static bool EndsWith<T>(this ReadOnlySpan<T> span, ReadOnlySpan<T> value) =>
        value.Length <= span.Length && Eql(span.Slice(span.Length - value.Length), value);

    /// <summary>Returns the index of the first <c>value</c>, or -1.</summary>
    public static int IndexOf<T>(this Span<T> span, T value) => IndexOf((ReadOnlySpan<T>)span, value);

    /// <summary>Returns the index of the first occurrence of <c>value</c>, or -1.</summary>
    public static int IndexOf<T>(this Span<T> span, ReadOnlySpan<T> value) => IndexOf((ReadOnlySpan<T>)span, value);

    /// <summary>Returns the index of the last <c>value</c>, or -1.</summary>
    public static int LastIndexOf<T>(this Span<T> span, T value) => LastIndexOf((ReadOnlySpan<T>)span, value);

    /// <summary>Returns the index of the last occurrence of <c>value</c>, or -1.</summary>
    public static int LastIndexOf<T>(this Span<T> span, ReadOnlySpan<T> value) => LastIndexOf((ReadOnlySpan<T>)span, value);

    /// <summary>Returns whether <c>span</c> begins with <c>value</c>.</summary>
    public static bool StartsWith<T>(this Span<T> span, ReadOnlySpan<T> value) => StartsWith((ReadOnlySpan<T>)span, value);

    /// <summary>Returns whether <c>span</c> ends with <c>value</c>.</summary>
    public static bool EndsWith<T>(this Span<T> span, ReadOnlySpan<T> value) => EndsWith((ReadOnlySpan<T>)span, value);

    /// <summary>Copies <c>source</c> into <c>destination</c>; a destination shorter than the source, or one that overlaps it, is illegal behavior.</summary>
    public static void Copy<T>(ReadOnlySpan<T> source, Span<T> destination)
    {
        Span<T> target = destination.Slice(0, source.Length);
        if (Overlaps(source, (ReadOnlySpan<T>)target))
        {
            Defect.Illegal("overlapping copy"u8);
        }

        for (int i = 0; i < source.Length; i++)
        {
            target[i] = source[i];
        }
    }

    /// <summary>Sets every element of <c>destination</c> to <c>value</c>.</summary>
    public static void Set<T>(Span<T> destination, T value)
    {
        for (int i = 0; i < destination.Length; i++)
        {
            destination[i] = value;
        }
    }

    /// <summary>Exchanges the values <c>a</c> and <c>b</c> refer to.</summary>
    public static void Swap<T>(ref T a, ref T b)
    {
        T held = a;
        a = b;
        b = held;
    }

    /// <summary>Allocates one <c>T</c> from <c>allocator</c>; panics when memory runs out.</summary>
    [AllocationPanic]
    public static unsafe T* Create<T>(IAllocator allocator) where T : unmanaged
    {
        if (TryCreate(allocator, out T* value).IsError)
        {
            Storage.OutOfMemory();
        }

        return value;
    }

    /// <summary>Allocates one <c>T</c> from <c>allocator</c> and gives its address in <c>value</c>, or returns <c>OutOfMemory</c>.</summary>
    public static unsafe Result<CDelta.Void, AllocError> TryCreate<T>(IAllocator allocator, out T* value) where T : unmanaged
    {
        value = null;
        if (!allocator.Alloc(SizeOf<T>(), AlignmentOf<T>()).TryGet(out Span<byte> bytes, out _))
        {
            return AllocError.OutOfMemory;
        }

        fixed (byte* start = bytes)
        {
            value = (T*)start;
        }

        return default;
    }

    /// <summary>Gives <c>value</c>, made by <c>Create</c>, back to <c>allocator</c>.</summary>
    public static unsafe void Destroy<T>(IAllocator allocator, T* value) where T : unmanaged
    {
        allocator.Free(new Span<byte>((byte*)value, (int)SizeOf<T>()));
    }

    /// <summary>Allocates <c>length</c> elements from <c>allocator</c>; panics when memory runs out.</summary>
    [AllocationPanic]
    public static Span<T> AllocSpan<T>(IAllocator allocator, int length)
    {
        if (!TryAllocSpan<T>(allocator, length).TryGet(out Span<T> span, out _))
        {
            Storage.OutOfMemory();
        }

        return span;
    }

    /// <summary>Allocates <c>length</c> elements from <c>allocator</c>, or returns <c>OutOfMemory</c>.</summary>
    public static Result<Span<T>, AllocError> TryAllocSpan<T>(IAllocator allocator, int length)
    {
        if (length < 0)
        {
            throw Panic("a negative length"u8);
        }

        if (length == 0)
        {
            return default(Span<T>);
        }

        if (!allocator.Alloc((nuint)length * SizeOf<T>(), AlignmentOf<T>()).TryGet(out Span<byte> bytes, out _))
        {
            return AllocError.OutOfMemory;
        }

        return MemoryMarshal.CreateSpan(ref Unsafe.As<byte, T>(ref bytes[0]), length);
    }

    /// <summary>Gives <c>span</c>, made by <c>AllocSpan</c>, back to <c>allocator</c>.</summary>
    public static void FreeSpan<T>(IAllocator allocator, ReadOnlySpan<T> span)
    {
        if (span.Length > 0)
        {
            allocator.Free(MemoryMarshal.CreateReadOnlySpan(ref Unsafe.As<T, byte>(ref Unsafe.AsRef(in span[0])), span.Length * (int)SizeOf<T>()));
        }
    }

    /// <summary>Copies <c>source</c> into memory from <c>allocator</c>; panics when memory runs out.</summary>
    [AllocationPanic]
    public static Span<T> Dupe<T>(IAllocator allocator, ReadOnlySpan<T> source)
    {
        if (!TryDupe(allocator, source).TryGet(out Span<T> copy, out _))
        {
            Storage.OutOfMemory();
        }

        return copy;
    }

    /// <summary>Copies <c>source</c> into memory from <c>allocator</c>, or returns <c>OutOfMemory</c>.</summary>
    public static Result<Span<T>, AllocError> TryDupe<T>(IAllocator allocator, ReadOnlySpan<T> source)
    {
        if (!TryAllocSpan<T>(allocator, source.Length).TryGet(out Span<T> copy, out AllocError error))
        {
            return error;
        }

        Copy(source, copy);
        return copy;
    }

    private static nuint SizeOf<T>() => (nuint)Unsafe.SizeOf<T>();

    private static nuint AlignmentOf<T>() => (nuint)TypeInfo.Of<T>().Alignment;
}

static unsafe class MemTests
{
    [Test]
    static Result EqlComparesLengthThenElements()
    {
        ReadOnlySpan<int> a = [1, 2, 3];
        Assert.True(Mem.Eql(a, [1, 2, 3])).Try();
        Assert.False(Mem.Eql(a, [1, 2])).Try();
        Assert.True(Mem.Eql(default(ReadOnlySpan<int>), default(ReadOnlySpan<int>))).Try();
        return Assert.False(Mem.Eql(a, [1, 2, 4]));
    }

    [Test]
    static Result IndexOfFindsFirstItemOrSequence()
    {
        ReadOnlySpan<int> span = [5, 6, 7, 6, 7];
        Assert.Equal(1, span.IndexOf(6)).Try();
        Assert.Equal(-1, span.IndexOf(9)).Try();
        Assert.Equal(2, span.IndexOf([7, 6])).Try();
        Assert.Equal(-1, span.IndexOf([7, 5])).Try();
        Assert.Equal(0, span.IndexOf(default(ReadOnlySpan<int>))).Try();
        return Assert.Equal(-1, default(ReadOnlySpan<int>).IndexOf([1]));
    }

    [Test]
    static Result LastIndexOfFindsLastItemOrSequence()
    {
        ReadOnlySpan<int> span = [5, 6, 7, 6, 7];
        Assert.Equal(3, span.LastIndexOf(6)).Try();
        Assert.Equal(-1, span.LastIndexOf(9)).Try();
        Assert.Equal(3, span.LastIndexOf([6, 7])).Try();
        Assert.Equal(-1, span.LastIndexOf([7, 5])).Try();
        return Assert.Equal(5, span.LastIndexOf(default(ReadOnlySpan<int>)));
    }

    [Test]
    static Result StartsAndEndsWith()
    {
        ReadOnlySpan<int> span = [1, 2, 3];
        Assert.True(span.StartsWith([1, 2])).Try();
        Assert.False(span.StartsWith([2, 3])).Try();
        Assert.False(span.StartsWith([1, 2, 3, 4])).Try();
        Assert.True(span.EndsWith([2, 3])).Try();
        Assert.False(span.EndsWith([1, 2])).Try();
        Assert.False(span.EndsWith([0, 1, 2, 3])).Try();
        Assert.True(span.StartsWith(default(ReadOnlySpan<int>))).Try();
        return Assert.True(span.EndsWith(default(ReadOnlySpan<int>)));
    }

    [Test]
    static Result SpanOverloadsMatchReadOnlySpanOnes()
    {
        int* items = stackalloc int[] { 1, 2, 3, 2 };
        var span = new Span<int>(items, 4);
        Assert.Equal(1, span.IndexOf(2)).Try();
        Assert.Equal(1, span.IndexOf([2, 3])).Try();
        Assert.Equal(3, span.LastIndexOf(2)).Try();
        Assert.Equal(1, span.LastIndexOf([2, 3])).Try();
        Assert.True(span.StartsWith([1, 2])).Try();
        return Assert.True(span.EndsWith([3, 2]));
    }

    [Test]
    static Result CopyWritesTheSourceIntoTheStartOfTheDestination()
    {
        int* items = stackalloc int[] { 9, 9, 9, 9 };
        var destination = new Span<int>(items, 4);
        Mem.Copy<int>([1, 2], destination);
        return Assert.True(Mem.Eql<int>(destination, [1, 2, 9, 9]));
    }

    [Test]
    static Result SetFillsEveryElement()
    {
        int* items = stackalloc int[3];
        var destination = new Span<int>(items, 3);
        Mem.Set(destination, 7);
        Assert.True(Mem.Eql<int>(destination, [7, 7, 7])).Try();
        Mem.Set(default(Span<int>), 1);
        return default;
    }

    [Test]
    static Result SwapExchangesValues()
    {
        int a = 1;
        int b = 2;
        Mem.Swap(ref a, ref b);
        Assert.Equal(2, a).Try();
        return Assert.Equal(1, b);
    }

    [Test]
    static Result CreateAndDestroyGiveAWritableValue()
    {
        IAllocator allocator = Testing.Allocator();
        long* value = Mem.Create<long>(allocator);
        *value = 123456789012;
        Assert.Equal(123456789012, *value).Try();
        Mem.Destroy(allocator, value);
        return default;
    }

    [Test]
    static Result TryCreateGivesAWritableValue()
    {
        IAllocator allocator = Testing.Allocator();
        Mem.TryCreate(allocator, out long* value).Try();
        *value = 42;
        Assert.Equal(42, *value).Try();
        Mem.Destroy(allocator, value);
        return default;
    }

    [Test]
    static Result TryCreateReportsOutOfMemory()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 0);
        IAllocator allocator = Interface<IAllocator>.Of(ref failing);
        return Assert.Error(AllocError.OutOfMemory, Mem.TryCreate(allocator, out long* _));
    }

    [Test(Panics = "out of memory")]
    static void CreatePanicsWhenMemoryRunsOut()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 0);
        _ = Mem.Create<long>(Interface<IAllocator>.Of(ref failing));
    }

    [Test]
    static Result AllocSpanGivesTheLengthAndFreeSpanReturnsIt()
    {
        IAllocator allocator = Testing.Allocator();
        Span<int> span = Mem.AllocSpan<int>(allocator, 5);
        Assert.Equal(5, span.Length).Try();
        Assert.Equal(0, (int)((nuint)Unsafe.AsPointer(ref span[0]) % (nuint)sizeof(int))).Try();
        Mem.FreeSpan<int>(allocator, span);
        return default;
    }

    [Test]
    static Result AllocSpanOfZeroLengthAllocatesNothing()
    {
        var counting = new FailingAllocator(Testing.Allocator(), 0);
        IAllocator allocator = Interface<IAllocator>.Of(ref counting);
        Span<int> span = Mem.AllocSpan<int>(allocator, 0);
        Assert.Equal(0, span.Length).Try();
        Mem.FreeSpan<int>(allocator, span);
        return Assert.Equal(0, counting.Allocations());
    }

    [Test]
    static Result TryAllocSpanGivesTheLength()
    {
        IAllocator allocator = Testing.Allocator();
        Span<int> span = Assert.Ok(Mem.TryAllocSpan<int>(allocator, 3)).Try();
        Assert.Equal(3, span.Length).Try();
        Mem.FreeSpan<int>(allocator, span);
        return default;
    }

    [Test]
    static Result TryAllocSpanReportsOutOfMemory()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 0);
        IAllocator allocator = Interface<IAllocator>.Of(ref failing);
        return Assert.Error(AllocError.OutOfMemory, Mem.TryAllocSpan<int>(allocator, 100));
    }

    [Test(Panics = "out of memory")]
    static void AllocSpanPanicsWhenMemoryRunsOut()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 0);
        _ = Mem.AllocSpan<int>(Interface<IAllocator>.Of(ref failing), 100);
    }

    [Test]
    static Result DupeCopiesIntoNewMemory()
    {
        IAllocator allocator = Testing.Allocator();
        ReadOnlySpan<int> source = [4, 5, 6];
        Span<int> copy = Mem.Dupe(allocator, source);
        Assert.True(Mem.Eql<int>(copy, source)).Try();
        Mem.FreeSpan<int>(allocator, copy);
        return default;
    }

    [Test]
    static Result TryDupeCopiesIntoNewMemory()
    {
        IAllocator allocator = Testing.Allocator();
        Span<int> copy = Assert.Ok(Mem.TryDupe<int>(allocator, [7, 8])).Try();
        Assert.True(Mem.Eql<int>(copy, [7, 8])).Try();
        Mem.FreeSpan<int>(allocator, copy);
        return default;
    }

    [Test]
    static Result TryDupeReportsOutOfMemory()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 0);
        IAllocator allocator = Interface<IAllocator>.Of(ref failing);
        return Assert.Error(AllocError.OutOfMemory, Mem.TryDupe<int>(allocator, [1, 2, 3]));
    }

    [Test(Panics = "out of memory")]
    static void DupePanicsWhenMemoryRunsOut()
    {
        var failing = new FailingAllocator(Testing.Allocator(), 0);
        _ = Mem.Dupe<int>(Interface<IAllocator>.Of(ref failing), [1, 2, 3]);
    }

    [Test(Panics = "overlapping copy")]
    static void CopyOfOverlappingSpansPanics()
    {
        int* storage = stackalloc int[8];
        var whole = new Span<int>(storage, 8);
        Mem.Copy(whole.Slice(0, 5), whole.Slice(3, 5));
    }

    [Test(Panics = "a negative length")]
    static void AllocSpanWithANegativeLengthPanics()
    {
        _ = Mem.AllocSpan<int>(Testing.Allocator(), -1);
    }
}
