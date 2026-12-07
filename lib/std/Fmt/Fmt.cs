using System.Runtime.CompilerServices;

namespace Std;

/// <summary>Formatting into writers, buffers and allocations.</summary>
public static class Fmt
{
    /// <summary>Formats the interpolated string into <c>writer</c> and returns the first error.</summary>
    public static Result Write(IWriter writer, [InterpolatedStringHandlerArgument("writer")] ref WriterHandler handler) => handler.Finish();

    extension(string)
    {
        /// <summary>Formats the interpolated string at the start of <c>buffer</c> and returns the text, or <c>NoSpaceLeft</c> when it does not fit.</summary>
        public static Result<string> Format(Span<byte> buffer, [InterpolatedStringHandlerArgument("buffer")] ref BufferHandler handler) => handler.Text();

        /// <summary>Formats the interpolated string into memory from <c>allocator</c> and returns exactly that allocation as text, or <c>OutOfMemory</c>.</summary>
        public static Result<string> Format(IAllocator allocator, [InterpolatedStringHandlerArgument("allocator")] ref AllocatorHandler handler) => handler.Text();
    }
}

static unsafe class FmtTests
{
    private const int Room = 4096;
    private const int PendingCapacity = 512;

    [Test]
    static Result WriteSendsTheFormattedTextToTheWriter()
    {
        byte* storage = stackalloc byte[Room];
        var writer = new TestWriter(storage, Room);
        int count = 3;
        Assert.Ok(Fmt.Write(Interface<IWriter>.Of(ref writer), $"{count} items, {1.5:F2}")).Try();
        return Assert.Equal("3 items, 1.50", writer.Text());
    }

    [Test]
    static Result WriteBuffersAndWritesOnceForShortText()
    {
        byte* storage = stackalloc byte[Room];
        var writer = new TestWriter(storage, Room);
        Assert.Ok(Fmt.Write(Interface<IWriter>.Of(ref writer), $"a{1}b{2}c")).Try();
        Assert.Equal("a1b2c", writer.Text()).Try();
        return Assert.Equal(1, writer.Writes);
    }

    [Test]
    static Result WriteFlushesWhenThePendingBufferIsFull()
    {
        byte* storage = stackalloc byte[Room];
        var writer = new TestWriter(storage, Room);
        string chunk = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        Assert.Ok(Fmt.Write(Interface<IWriter>.Of(ref writer), $"{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}{chunk}")).Try();
        Assert.Equal(20 * 64, writer.Length).Try();
        Assert.True(writer.Writes >= 2).Try();
        return Assert.True(1280 > PendingCapacity);
    }

    [Test]
    static Result WriteReturnsTheFirstErrorOfTheWriter()
    {
        byte* storage = stackalloc byte[Room];
        var writer = new TestWriter(storage, 4);
        Result result = Fmt.Write(Interface<IWriter>.Of(ref writer), $"too long for the writer");
        return Assert.Error(Fail(IoError.BrokenPipe), result);
    }

    [Test]
    static Result FormatToABufferGivesATextOverItsStart()
    {
        byte* storage = stackalloc byte[32];
        var buffer = new Span<byte>(storage, 32);
        string text = Assert.Ok(string.Format(buffer, $"n={42}")).Try();
        Assert.Equal("n=42", text).Try();
        ReadOnlySpan<byte> bytes = text;
        return Assert.True(Mem.Eql(bytes, buffer.Slice(0, 4)));
    }

    [Test]
    static Result FormatToABufferReportsNoSpaceLeft()
    {
        byte* storage = stackalloc byte[4];
        var buffer = new Span<byte>(storage, 4);
        Assert.Error(Fail(IoError.NoSpaceLeft), string.Format(buffer, $"{12345}")).Try();
        Assert.Ok(string.Format(buffer, $"{1234}")).Try();
        return Assert.Error(Fail(IoError.NoSpaceLeft), string.Format(buffer, $"ab{12}c"));
    }

    [Test]
    static Result FormatToAnAllocatorGivesExactlyTheAllocation()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        string text = Assert.Ok(string.Format(allocator, $"hello {"world"} {7}")).Try();
        Assert.Equal("hello world 7", text).Try();
        Assert.Equal(1, backing.Live).Try();
        allocator.Free(text);
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result FormatToAnAllocatorGrowsForLongText()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        string part = "0123456789012345678901234567890123456789";
        string text = Assert.Ok(string.Format(allocator, $"{part}{part}{part}{part}")).Try();
        ReadOnlySpan<byte> bytes = text;
        Assert.Equal(160, bytes.Length).Try();
        Assert.Equal(1, backing.Live).Try();
        allocator.Free(text);
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result FormatToAnAllocatorReportsOutOfMemoryAndLeavesNothingAllocated()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        backing.FailAfter = 0;
        Assert.Error(Fail(AllocError.OutOfMemory), string.Format(allocator, $"{1}")).Try();
        Assert.Equal(0, backing.Live).Try();
        backing.FailAfter = 1;
        string part = "0123456789012345678901234567890123456789";
        Assert.Error(Fail(AllocError.OutOfMemory), string.Format(allocator, $"{part}{part}{part}{part}{part}")).Try();
        return Assert.Equal(0, backing.Live);
    }

    [Test]
    static Result AnEmptyFormatGivesAnEmptyText()
    {
        byte* storage = stackalloc byte[Room];
        var backing = new TestAllocator(storage, Room);
        IAllocator allocator = Interface<IAllocator>.Of(ref backing);
        string text = Assert.Ok(string.Format(allocator, $"")).Try();
        ReadOnlySpan<byte> bytes = text;
        Assert.Equal(0, bytes.Length).Try();
        return default;
    }

    [Test]
    static Result AlignmentAndSpecifiersCombineInABufferHandler()
    {
        byte* storage = stackalloc byte[64];
        var buffer = new Span<byte>(storage, 64);
        string text = Assert.Ok(string.Format(buffer, $"[{255,6}][{255,-6}][{255:x}][{255,6:x}][{255,-6:x}]")).Try();
        return Assert.Equal("[   255][255   ][ff][    ff][ff    ]", text);
    }
}
