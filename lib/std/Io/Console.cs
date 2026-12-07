namespace Std;

/// <summary>The standard streams.</summary>
public static unsafe class Console
{
    private const int StandardInput = 0;
    private const int StandardOutput = 1;
    private const int StandardError = 2;
    private const int LineBufferSize = 512;

    /// <summary>Writes <c>value</c> to standard output with one write.</summary>
    public static Result Write(ReadOnlySpan<byte> value)
    {
        File output = OpenStandardOutput();
        return output.Write(value);
    }

    /// <summary>Formats an interpolated string and writes it to standard output.</summary>
    public static Result Write(ref ConsoleHandler handler) => handler.Finish();

    /// <summary>Formats an interpolated string and writes it to standard output followed by a newline.</summary>
    public static Result WriteLine(ref ConsoleHandler handler) => handler.FinishLine();

    /// <summary>Writes a newline to standard output.</summary>
    public static Result WriteLine()
    {
        return Write("\n"u8);
    }

    /// <summary>Writes <c>value</c> and a newline to standard output.</summary>
    public static Result WriteLine(ReadOnlySpan<byte> value)
    {
        if (value.Length >= LineBufferSize)
        {
            Write(value).Try();
            return WriteLine();
        }

        byte* storage = stackalloc byte[LineBufferSize];
        var line = new Span<byte>(storage, value.Length + 1);
        Mem.Copy(value, line.Slice(0, value.Length));
        line[value.Length] = (byte)'\n';
        return Write(line);
    }

    /// <summary>Returns the standard input as a file.</summary>
    public static File OpenStandardInput()
    {
        return new File { Handle = StandardHandle(StandardInput) };
    }

    /// <summary>Returns the standard output as a file.</summary>
    public static File OpenStandardOutput()
    {
        return new File { Handle = StandardHandle(StandardOutput) };
    }

    /// <summary>Returns the standard error as a file.</summary>
    public static File OpenStandardError()
    {
        return new File { Handle = StandardHandle(StandardError) };
    }

    private static nint StandardHandle(int stream)
    {
#if OS_WINDOWS
        return Win32.GetStdHandle(Win32.FirstStandardHandle - (uint)stream);
#else
        return stream;
#endif
    }
}

static unsafe class ConsoleTests
{
    [Test]
    static Result WriteAndWriteLineReportSuccess()
    {
        Assert.Ok(Console.Write("console write\n"u8)).Try();
        Assert.Ok(Console.WriteLine()).Try();
        Assert.Ok(Console.WriteLine("console line"u8)).Try();
        Assert.Ok(Console.Write($"formatted {1}\n")).Try();
        return Assert.Ok(Console.WriteLine($"formatted line {2}"));
    }

    [Test]
    static Result WriteLineOfALongLineWritesTheWholeText()
    {
        byte* text = stackalloc byte[1000];
        for (int i = 0; i < 1000; i++)
        {
            text[i] = (byte)'x';
        }

        return Assert.Ok(Console.WriteLine(new ReadOnlySpan<byte>(text, 1000)));
    }

#if !OS_WINDOWS
    [Test]
    static Result StandardStreamsAreTheThreeDescriptors()
    {
        Assert.Equal(0, (int)Console.OpenStandardInput().Handle).Try();
        Assert.Equal(1, (int)Console.OpenStandardOutput().Handle).Try();
        return Assert.Equal(2, (int)Console.OpenStandardError().Handle);
    }
#endif
}
