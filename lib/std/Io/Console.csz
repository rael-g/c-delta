namespace Std;

/// <summary>The standard streams.</summary>
public static unsafe class Console
{
    private const int StandardInput = 0;
    private const int StandardOutput = 1;
    private const int StandardError = 2;
    private const int LineBufferSize = 512;
    private const int BrokenPipeExitCode = 1;

#if !(OS_WINDOWS || OS_WASI || OS_FREESTANDING)
    private const int BrokenPipeSignal = 13;
    private const nint DefaultSignalAction = 0;
    private const int KilledBySignalExitBase = 128;

    [DllImport("c")]
    private static extern nint signal(int number, nint handler);

    [DllImport("c")]
    private static extern int raise(int number);
#endif

    /// <summary>Writes <c>value</c> to standard output with one write; a closed pipe ends the program quietly and any other failure panics.</summary>
    public static void Write(ReadOnlySpan<byte> value)
    {
        File output = OpenStandardOutput();
        Settle(output.Write(value));
    }

    /// <summary>Formats an interpolated string and writes it to standard output; a closed pipe ends the program quietly and any other failure panics.</summary>
    public static void Write(ref ConsoleHandler handler) => Settle(handler.Finish());

    /// <summary>Formats an interpolated string and writes it to standard output followed by a newline; a closed pipe ends the program quietly and any other failure panics.</summary>
    public static void WriteLine(ref ConsoleHandler handler) => Settle(handler.FinishLine());

    /// <summary>Writes a newline to standard output; a closed pipe ends the program quietly and any other failure panics.</summary>
    public static void WriteLine()
    {
        Write("\n"u8);
    }

    /// <summary>Writes <c>value</c> and a newline to standard output; a closed pipe ends the program quietly and any other failure panics.</summary>
    public static void WriteLine(ReadOnlySpan<byte> value)
    {
        if (value.Length >= LineBufferSize)
        {
            Write(value);
            WriteLine();
            return;
        }

        byte* storage = stackalloc byte[LineBufferSize];
        var line = new Span<byte>(storage, value.Length + 1);
        Mem.Copy(value, line.Slice(0, value.Length));
        line[value.Length] = (byte)'\n';
        Write(line);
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

    private static void Settle(Result written)
    {
        if (!written.IsError)
        {
            return;
        }

        if (Mem.Eql(written.Error.Name, Fail(IoError.BrokenPipe).Name))
        {
            EndQuietly();
        }

        throw Panic("writing to the standard output failed"u8);
    }

    private static void EndQuietly()
    {
#if OS_WINDOWS || OS_WASI || OS_FREESTANDING
        Process.Exit(BrokenPipeExitCode);
#else
        _ = signal(BrokenPipeSignal, DefaultSignalAction);
        _ = raise(BrokenPipeSignal);
        Process.Exit(KilledBySignalExitBase + BrokenPipeSignal);
#endif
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
    static void WriteAndWriteLineReturnNothing()
    {
        Console.Write("console write\n"u8);
        Console.WriteLine();
        Console.WriteLine("console line"u8);
        Console.Write($"formatted {1}\n");
        Console.WriteLine($"formatted line {2}");
    }

    [Test]
    static void WriteLineOfALongLineWritesTheWholeText()
    {
        byte* text = stackalloc byte[1000];
        for (int i = 0; i < 1000; i++)
        {
            text[i] = (byte)'x';
        }

        Console.WriteLine(new ReadOnlySpan<byte>(text, 1000));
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
