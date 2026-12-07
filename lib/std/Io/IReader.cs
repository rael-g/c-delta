namespace Std;

/// <summary>A source of bytes.</summary>
public interface IReader
{
    /// <summary>Reads up to <c>buffer.Length</c> bytes and returns the count, 0 only at the end of the stream or for an empty buffer.</summary>
    Result<int> Read(Span<byte> buffer);

    /// <summary>Reads until <c>buffer</c> is full, or fails with <c>EndOfStream</c> before that.</summary>
    Result ReadExactly(Span<byte> buffer)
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

static unsafe class ReaderTests
{
    [Test]
    static Result ReadExactlyReadsUntilTheBufferIsFull()
    {
        byte* data = stackalloc byte[] { 1, 2, 3, 4, 5 };
        var source = new TestReader(data, 5, 2);
        IReader reader = Interface<IReader>.Of(ref source);
        byte* out1 = stackalloc byte[5];
        Assert.Ok(reader.ReadExactly(new Span<byte>(out1, 5))).Try();
        Assert.Equal(1, (int)out1[0]).Try();
        return Assert.Equal(5, (int)out1[4]);
    }

    [Test]
    static Result ReadExactlyFailsWithEndOfStreamBeforeTheBufferIsFull()
    {
        byte* data = stackalloc byte[] { 1, 2 };
        var source = new TestReader(data, 2, 8);
        IReader reader = Interface<IReader>.Of(ref source);
        byte* out1 = stackalloc byte[5];
        return Assert.Error(Fail(IoError.EndOfStream), reader.ReadExactly(new Span<byte>(out1, 5)));
    }

    [Test]
    static Result ReadExactlyPassesOnTheErrorOfRead()
    {
        byte* data = stackalloc byte[] { 1, 2, 3 };
        var source = new TestReader(data, 3, 1);
        source.FailAfter = 1;
        IReader reader = Interface<IReader>.Of(ref source);
        byte* out1 = stackalloc byte[3];
        return Assert.Error(Fail(IoError.InputOutput), reader.ReadExactly(new Span<byte>(out1, 3)));
    }

    [Test]
    static Result ReadExactlyOfAnEmptyBufferSucceedsWithoutReading()
    {
        byte* data = stackalloc byte[] { 1 };
        var source = new TestReader(data, 1, 1);
        IReader reader = Interface<IReader>.Of(ref source);
        Assert.Ok(reader.ReadExactly(default(Span<byte>))).Try();
        return Assert.Equal(0, source.Reads);
    }
}
