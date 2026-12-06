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
