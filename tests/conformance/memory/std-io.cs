using CDelta;
using Std;
using System;

struct Memory : IReader, IWriter
{
    public Span<byte> Data;
    public int Length;
    public int Position;
    public int Chunk;
    public int Writes;

    public Result<int> Read(Span<byte> buffer)
    {
        int count = Length - Position;
        if (count > Chunk) count = Chunk;
        if (count > buffer.Length) count = buffer.Length;
        Mem.Copy<byte>(Data.Slice(Position, count), buffer.Slice(0, count));
        Position += count;
        return count;
    }

    public Result ReadExactly(Span<byte> buffer)
    {
        int filled = 0;
        while (filled < buffer.Length)
        {
            int count = Read(buffer.Slice(filled)).Try();
            if (count == 0) return Fail(IoError.EndOfStream);
            filled += count;
        }

        return default;
    }

    public Result Write(ReadOnlySpan<byte> buffer)
    {
        Mem.Copy(buffer, Data.Slice(Length, buffer.Length));
        Length += buffer.Length;
        Writes++;
        return default;
    }

    public Result Flush() => default;
}

static class Program
{
    static unsafe Result<int> Check()
    {
        byte* data = stackalloc byte[64];
        byte* buffer = stackalloc byte[4];
        var writer = new BufferedWriter<Memory>(new Memory { Data = new Span<byte>(data, 64), Chunk = 3 }, new Span<byte>(buffer, 4));
        writer.Write("ab"u8).Try();
        if (writer.Inner.Writes != 0) return 1;
        writer.Write("cdefghij"u8).Try();
        if (writer.Inner.Writes != 2 || writer.Inner.Length != 8) return 2;
        writer.Flush().Try();
        if (writer.Inner.Writes != 3 || writer.Inner.Length != 10) return 3;

        byte* small = stackalloc byte[4];
        byte* out8 = stackalloc byte[8];
        var reader = new BufferedReader<Memory>(writer.Inner, new Span<byte>(small, 4));
        if (reader.Read(new Span<byte>(out8, 1)).Try() != 1 || out8[0] != 'a') return 4;
        reader.ReadExactly(new Span<byte>(out8, 8)).Try();
        if (out8[0] != 'b' || out8[7] != 'i') return 5;
        Result end = reader.ReadExactly(new Span<byte>(out8, 8));
        if (!end.IsError) return 6;
        Console.Write("one "u8).Try();
        Console.WriteLine("two"u8).Try();
        Console.WriteLine().Try();
        File output = Console.OpenStandardOutput();
        var buffered = new BufferedWriter<File>(output, new Span<byte>(buffer, 4));
        buffered.Write("three\n"u8).Try();
        buffered.Flush().Try();
        return 0;
    }

    static int Main()
    {
        Result<int> result = Check();
        if (result.IsError) return 100;
        return result.Value;
    }
}
