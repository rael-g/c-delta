namespace Std;

/// <summary>A writer that buffers another writer in memory the caller gives.</summary>
public struct BufferedWriter<T> : IWriter where T : IWriter
{
    /// <summary>The writer that is buffered.</summary>
    public T Inner;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public Span<byte> _buffer;
    /// <summary>State of the implementation; not part of the contract.</summary>
    public int _used;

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
