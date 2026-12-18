namespace Std;

/// <summary>A sink of bytes.</summary>
public interface IWriter
{
    /// <summary>Writes the whole buffer or fails.</summary>
    Result Write(ReadOnlySpan<byte> buffer);

    /// <summary>Writes out what the writer holds.</summary>
    Result Flush();
}

static unsafe class WriterTests
{
    [Test]
    static Result AWriterReceivesWholeBuffersAndFlushes()
    {
        byte* storage = stackalloc byte[16];
        var sink = new TestWriter(storage, 16);
        IWriter writer = Interface<IWriter>.Of(ref sink);
        Assert.Ok(writer.Write("ab"u8)).Try();
        Assert.Ok(writer.Flush()).Try();
        Assert.Equal("ab", sink.Text()).Try();
        return Assert.Error(Fail(IoError.BrokenPipe), writer.Write("this is longer than sixteen"u8));
    }
}
