namespace Std;

/// <summary>A writer that buffers another writer in memory the caller gives.</summary>
public struct BufferedWriter<T> : IWriter where T : IWriter
{
    /// <summary>The writer that is buffered.</summary>
    public T Inner;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private Span<byte> _buffer;
    /// <summary>State of the implementation; not part of the contract.</summary>
    private int _used;

    /// <summary>Buffers <c>inner</c> in <c>buffer</c>.</summary>
    public BufferedWriter(T inner, Span<byte> buffer)
    {
        Inner = inner;
        _buffer = buffer;
        _used = 0;
    }

    /// <summary>Buffers <c>buffer</c>, writing to the inner writer only when the buffer is full.</summary>
    public Result Write(ReadOnlySpan<byte> buffer)
    {
        if (_buffer.Length == 0)
        {
            return Inner.Write(buffer);
        }

        ReadOnlySpan<byte> rest = buffer;
        while (rest.Length > 0)
        {
            if (_used == _buffer.Length)
            {
                Drain().Try();
            }

            int count = _buffer.Length - _used;
            if (count > rest.Length)
            {
                count = rest.Length;
            }

            Mem.Copy(rest.Slice(0, count), _buffer.Slice(_used, count));
            _used += count;
            rest = rest.Slice(count);
        }

        if (_used == _buffer.Length)
        {
            Drain().Try();
        }

        return default;
    }

    /// <summary>Writes the buffered bytes to the inner writer and flushes it.</summary>
    public Result Flush()
    {
        Drain().Try();
        return Inner.Flush();
    }

    private Result Drain()
    {
        if (_used > 0)
        {
            Inner.Write(_buffer.Slice(0, _used)).Try();
            _used = 0;
        }

        return default;
    }
}

static unsafe class BufferedWriterTests
{
    private const int Room = 256;

    [Test]
    static Result WritesStayBufferedUntilFullOrFlushed()
    {
        byte* sink = stackalloc byte[Room];
        byte* storage = stackalloc byte[8];
        var writer = new BufferedWriter<TestWriter>(new TestWriter(sink, Room), new Span<byte>(storage, 8));
        Assert.Ok(writer.Write("abc"u8)).Try();
        Assert.Ok(writer.Write("de"u8)).Try();
        Assert.Equal(0, writer.Inner.Length).Try();
        Assert.Ok(writer.Flush()).Try();
        Assert.Equal("abcde", writer.Inner.Text()).Try();
        Assert.Equal(1, writer.Inner.Flushes).Try();
        Assert.Ok(writer.Flush()).Try();
        return Assert.Equal(1, writer.Inner.Writes);
    }

    [Test]
    static Result AFullBufferIsWrittenOut()
    {
        byte* sink = stackalloc byte[Room];
        byte* storage = stackalloc byte[4];
        var writer = new BufferedWriter<TestWriter>(new TestWriter(sink, Room), new Span<byte>(storage, 4));
        Assert.Ok(writer.Write("abcd"u8)).Try();
        Assert.Equal("abcd", writer.Inner.Text()).Try();
        Assert.Ok(writer.Write("efghij"u8)).Try();
        Assert.Equal("abcdefgh", writer.Inner.Text()).Try();
        Assert.Ok(writer.Flush()).Try();
        return Assert.Equal("abcdefghij", writer.Inner.Text());
    }

    [Test]
    static Result AWriterWithoutABufferWritesThrough()
    {
        byte* sink = stackalloc byte[Room];
        var writer = new BufferedWriter<TestWriter>(new TestWriter(sink, Room), default(Span<byte>));
        Assert.Ok(writer.Write("abc"u8)).Try();
        Assert.Equal("abc", writer.Inner.Text()).Try();
        return Assert.Equal(1, writer.Inner.Writes);
    }

    [Test]
    static Result AnEmptyWriteChangesNothing()
    {
        byte* sink = stackalloc byte[Room];
        byte* storage = stackalloc byte[4];
        var writer = new BufferedWriter<TestWriter>(new TestWriter(sink, Room), new Span<byte>(storage, 4));
        Assert.Ok(writer.Write(default(ReadOnlySpan<byte>))).Try();
        Assert.Ok(writer.Flush()).Try();
        return Assert.Equal(0, writer.Inner.Writes);
    }

    [Test]
    static Result TheErrorOfTheInnerWriterIsReturned()
    {
        byte* sink = stackalloc byte[Room];
        byte* storage = stackalloc byte[4];
        TestWriter inner = new TestWriter(sink, Room);
        inner.FailAfter = 0;
        var writer = new BufferedWriter<TestWriter>(inner, new Span<byte>(storage, 4));
        Assert.Error(Fail(IoError.BrokenPipe), writer.Write("abcdef"u8)).Try();
        var flushing = new BufferedWriter<TestWriter>(inner, new Span<byte>(storage, 4));
        Assert.Ok(flushing.Write("ab"u8)).Try();
        return Assert.Error(Fail(IoError.BrokenPipe), flushing.Flush());
    }
}
