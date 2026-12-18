namespace Std;

internal unsafe struct TestWriter : IWriter
{
    public byte* Start;
    public int Capacity;
    public int Length;
    public int Writes;
    public int Flushes;
    public int FailAfter;

    public TestWriter(byte* buffer, int capacity)
    {
        Start = buffer;
        Capacity = capacity;
        Length = 0;
        Writes = 0;
        Flushes = 0;
        FailAfter = -1;
    }

    public readonly string Text() => Utf8.Trusted(new ReadOnlySpan<byte>(Start, Length));

    public Result Write(ReadOnlySpan<byte> buffer)
    {
        if ((FailAfter >= 0 && Writes >= FailAfter) || buffer.Length > Capacity - Length)
        {
            return Fail(IoError.BrokenPipe);
        }

        for (int i = 0; i < buffer.Length; i++)
        {
            Start[Length + i] = buffer[i];
        }

        Length += buffer.Length;
        Writes++;
        return default;
    }

    public Result Flush()
    {
        Flushes++;
        return default;
    }
}

internal unsafe struct TestReader : IReader
{
    public byte* Start;
    public int Length;
    public int Position;
    public int Chunk;
    public int Reads;
    public int FailAfter;

    public TestReader(byte* data, int length, int chunk)
    {
        Start = data;
        Length = length;
        Position = 0;
        Chunk = chunk;
        Reads = 0;
        FailAfter = -1;
    }

    public Result<int> Read(Span<byte> buffer)
    {
        if (FailAfter >= 0 && Reads >= FailAfter)
        {
            return Fail(IoError.InputOutput);
        }

        Reads++;
        int count = Length - Position;
        if (count > buffer.Length)
        {
            count = buffer.Length;
        }

        if (count > Chunk)
        {
            count = Chunk;
        }

        for (int i = 0; i < count; i++)
        {
            buffer[i] = Start[Position + i];
        }

        Position += count;
        return count;
    }
}
