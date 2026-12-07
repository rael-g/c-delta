namespace Std;

/// <summary>A reader that buffers another reader in memory the caller gives.</summary>
public struct BufferedReader<T> : IReader where T : IReader
{
    /// <summary>The reader that is buffered.</summary>
    public T Inner;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public Span<byte> _buffer;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public int _start;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public int _end;

    /// <summary>Buffers <c>inner</c> in <c>buffer</c>.</summary>
    public BufferedReader(T inner, Span<byte> buffer)
    {
        Inner = inner;
        _buffer = buffer;
        _start = 0;
        _end = 0;
    }

    /// <summary>Reads up to <c>buffer.Length</c> bytes, from the buffer first, and returns the count, 0 only at the end of the stream.</summary>
    public Result<int> Read(Span<byte> buffer)
    {
        if (buffer.Length == 0)
        {
            return 0;
        }

        if (_start == _end)
        {
            if (buffer.Length >= _buffer.Length)
            {
                return Inner.Read(buffer);
            }

            _end = Inner.Read(_buffer).Try();
            _start = 0;
        }

        int count = _end - _start;
        if (count > buffer.Length)
        {
            count = buffer.Length;
        }

        Mem.Copy<byte>(_buffer.Slice(_start, count), buffer.Slice(0, count));
        _start += count;
        return count;
    }

    /// <summary>Returns the next line without its terminator as a view of the buffer, valid until the next read, or null at the end of the stream; <c>StreamTooLong</c> when the buffer fills, <c>InvalidUtf8</c> for a line that is not UTF-8.</summary>
    public Result<string?> ReadLine()
    {
        int scanned = 0;
        while (true)
        {
            for (int i = _start + scanned; i < _end; i++)
            {
                if (_buffer[i] == (byte)'\n')
                {
                    int length = i - _start;
                    if (length > 0 && _buffer[i - 1] == (byte)'\r')
                    {
                        length--;
                    }

                    int first = _start;
                    _start = i + 1;
                    return Line(first, length);
                }
            }

            scanned = _end - _start;
            if (scanned == _buffer.Length)
            {
                return Fail(IoError.StreamTooLong);
            }

            Compact();
            int count = Inner.Read(_buffer.Slice(_end)).Try();
            if (count == 0)
            {
                if (scanned == 0)
                {
                    string? none = null;
                    return none;
                }

                int first = _start;
                _start = _end;
                return Line(first, scanned);
            }

            _end += count;
        }
    }

    private Result<string?> Line(int start, int length)
    {
        ReadOnlySpan<byte> bytes = _buffer.Slice(start, length);
        if (!Utf8.IsValid(bytes))
        {
            return Fail(IoError.InvalidUtf8);
        }

        string? line = Utf8.Trusted(bytes);
        return line;
    }

    private void Compact()
    {
        if (_start == 0)
        {
            return;
        }

        int kept = _end - _start;
        for (int i = 0; i < kept; i++)
        {
            _buffer[i] = _buffer[_start + i];
        }

        _start = 0;
        _end = kept;
    }

    /// <summary>Reads until <c>buffer</c> is full, or fails with <c>EndOfStream</c> before that.</summary>
    public Result ReadExactly(Span<byte> buffer)
    {
        int filled = 0;
        while (filled < buffer.Length)
        {
            int count = Read(buffer.Slice(filled)).Try();
            if (count == 0)
            {
                return Fail(IoError.EndOfStream);
            }

            filled += count;
        }

        return default;
    }
}

static unsafe class BufferedReaderTests
{
    private const int Room = 64;

    private static TestReader Source(ReadOnlySpan<byte> data, int chunk)
    {
        fixed (byte* start = data)
        {
            return new TestReader(start, data.Length, chunk);
        }
    }

    [Test]
    static Result ReadGivesBufferedBytesInPieces()
    {
        byte* storage = stackalloc byte[Room];
        var reader = new BufferedReader<TestReader>(Source("abcdefgh"u8, 100), new Span<byte>(storage, Room));
        byte* out1 = stackalloc byte[3];
        Assert.Equal(3, Assert.Ok(reader.Read(new Span<byte>(out1, 3))).Try()).Try();
        Assert.True(Mem.Eql(new ReadOnlySpan<byte>(out1, 3), "abc"u8)).Try();
        Assert.Equal(3, Assert.Ok(reader.Read(new Span<byte>(out1, 3))).Try()).Try();
        Assert.True(Mem.Eql(new ReadOnlySpan<byte>(out1, 3), "def"u8)).Try();
        Assert.Equal(2, Assert.Ok(reader.Read(new Span<byte>(out1, 3))).Try()).Try();
        Assert.Equal(1, reader.Inner.Reads).Try();
        return Assert.Equal(0, Assert.Ok(reader.Read(new Span<byte>(out1, 3))).Try());
    }

    [Test]
    static Result ReadOfAnEmptyBufferReadsNothing()
    {
        byte* storage = stackalloc byte[Room];
        var reader = new BufferedReader<TestReader>(Source("abc"u8, 100), new Span<byte>(storage, Room));
        Assert.Equal(0, Assert.Ok(reader.Read(default(Span<byte>))).Try()).Try();
        return Assert.Equal(0, reader.Inner.Reads);
    }

    [Test]
    static Result ALargeReadBypassesTheBuffer()
    {
        byte* storage = stackalloc byte[4];
        var reader = new BufferedReader<TestReader>(Source("abcdefgh"u8, 100), new Span<byte>(storage, 4));
        byte* big = stackalloc byte[8];
        Assert.Equal(8, Assert.Ok(reader.Read(new Span<byte>(big, 8))).Try()).Try();
        Assert.True(Mem.Eql(new ReadOnlySpan<byte>(big, 8), "abcdefgh"u8)).Try();
        return Assert.Equal(1, reader.Inner.Reads);
    }

    [Test]
    static Result ReadPassesOnTheErrorOfTheInnerReader()
    {
        byte* storage = stackalloc byte[Room];
        TestReader inner = Source("abc"u8, 100);
        inner.FailAfter = 0;
        var reader = new BufferedReader<TestReader>(inner, new Span<byte>(storage, Room));
        byte* out1 = stackalloc byte[2];
        return Assert.Error(Fail(IoError.InputOutput), reader.Read(new Span<byte>(out1, 2)));
    }

    [Test]
    static Result ReadExactlyFillsTheBufferAcrossShortReads()
    {
        byte* storage = stackalloc byte[Room];
        var reader = new BufferedReader<TestReader>(Source("abcdefgh"u8, 2), new Span<byte>(storage, Room));
        byte* out1 = stackalloc byte[7];
        Assert.Ok(reader.ReadExactly(new Span<byte>(out1, 7))).Try();
        return Assert.True(Mem.Eql(new ReadOnlySpan<byte>(out1, 7), "abcdefg"u8));
    }

    [Test]
    static Result ReadExactlyFailsWithEndOfStream()
    {
        byte* storage = stackalloc byte[Room];
        var reader = new BufferedReader<TestReader>(Source("abc"u8, 100), new Span<byte>(storage, Room));
        byte* out1 = stackalloc byte[5];
        return Assert.Error(Fail(IoError.EndOfStream), reader.ReadExactly(new Span<byte>(out1, 5)));
    }

    private static Result Line(ref BufferedReader<TestReader> reader, string expected)
    {
        string? line = Assert.Ok(reader.ReadLine()).Try();
        if (line is not { } text)
        {
            return Assert.True(false);
        }

        return Assert.Equal(expected, text);
    }

    private static Result NoLine(ref BufferedReader<TestReader> reader)
    {
        string? line = Assert.Ok(reader.ReadLine()).Try();
        return Assert.False(line.HasValue);
    }

    [Test]
    static Result ReadLineSplitsOnNewlinesAndStripsCarriageReturns()
    {
        byte* storage = stackalloc byte[Room];
        var reader = new BufferedReader<TestReader>(Source("one\ntwo\r\n\nlast"u8, 100), new Span<byte>(storage, Room));
        Line(ref reader, "one").Try();
        Line(ref reader, "two").Try();
        Line(ref reader, "").Try();
        Line(ref reader, "last").Try();
        return NoLine(ref reader);
    }

    [Test]
    static Result ReadLineKeepsALoneCarriageReturnInsideTheLine()
    {
        byte* storage = stackalloc byte[Room];
        var reader = new BufferedReader<TestReader>(Source("a\rb\n\r\n"u8, 100), new Span<byte>(storage, Room));
        Line(ref reader, "a\rb").Try();
        Line(ref reader, "").Try();
        return NoLine(ref reader);
    }

    [Test]
    static Result ReadLineOfAnEmptyStreamIsNull()
    {
        byte* storage = stackalloc byte[Room];
        var reader = new BufferedReader<TestReader>(Source(default(ReadOnlySpan<byte>), 100), new Span<byte>(storage, Room));
        return NoLine(ref reader);
    }

    [Test]
    static Result ReadLineJoinsPiecesAcrossShortReads()
    {
        byte* storage = stackalloc byte[Room];
        var reader = new BufferedReader<TestReader>(Source("hello world\nsecond"u8, 3), new Span<byte>(storage, Room));
        Line(ref reader, "hello world").Try();
        Line(ref reader, "second").Try();
        return NoLine(ref reader);
    }

    [Test]
    static Result ReadLineReportsStreamTooLongAndKeepsTheStartOfTheLine()
    {
        byte* storage = stackalloc byte[8];
        var reader = new BufferedReader<TestReader>(Source("0123456789\nok\n"u8, 100), new Span<byte>(storage, 8));
        Assert.Error(Fail(IoError.StreamTooLong), reader.ReadLine()).Try();
        byte* piece = stackalloc byte[8];
        Assert.Equal(8, Assert.Ok(reader.Read(new Span<byte>(piece, 8))).Try()).Try();
        Assert.True(Mem.Eql(new ReadOnlySpan<byte>(piece, 8), "01234567"u8)).Try();
        return default;
    }

    [Test]
    static Result ALineOfExactlyBufferMinusOneBytesFits()
    {
        byte* storage = stackalloc byte[8];
        var reader = new BufferedReader<TestReader>(Source("1234567\nz\n"u8, 100), new Span<byte>(storage, 8));
        Line(ref reader, "1234567").Try();
        return Line(ref reader, "z");
    }

    [Test]
    static Result ALastLineThatFillsTheBufferIsStreamTooLong()
    {
        byte* storage = stackalloc byte[4];
        var reader = new BufferedReader<TestReader>(Source("abcd"u8, 100), new Span<byte>(storage, 4));
        return Assert.Error(Fail(IoError.StreamTooLong), reader.ReadLine());
    }

    [Test]
    static Result ReadLineReportsInvalidUtf8AndConsumesTheLine()
    {
        byte* data = stackalloc byte[] { 0x61, 0xFF, 0x0A, 0x62, 0x0A };
        byte* storage = stackalloc byte[Room];
        var reader = new BufferedReader<TestReader>(new TestReader(data, 5, 100), new Span<byte>(storage, Room));
        Assert.Error(Fail(IoError.InvalidUtf8), reader.ReadLine()).Try();
        Line(ref reader, "b").Try();
        return NoLine(ref reader);
    }

    [Test]
    static Result ReadLinePassesOnTheErrorOfTheInnerReader()
    {
        byte* storage = stackalloc byte[Room];
        TestReader inner = Source("no newline yet"u8, 4);
        inner.FailAfter = 2;
        var reader = new BufferedReader<TestReader>(inner, new Span<byte>(storage, Room));
        return Assert.Error(Fail(IoError.InputOutput), reader.ReadLine());
    }

    [Test]
    static Result ReadAndReadLineShareTheBuffer()
    {
        byte* storage = stackalloc byte[Room];
        var reader = new BufferedReader<TestReader>(Source("ab\ncd\n"u8, 100), new Span<byte>(storage, Room));
        byte* one = stackalloc byte[1];
        Assert.Equal(1, Assert.Ok(reader.Read(new Span<byte>(one, 1))).Try()).Try();
        Assert.Equal(0x61, (int)one[0]).Try();
        Line(ref reader, "b").Try();
        return Line(ref reader, "cd");
    }
}
