namespace Std;

public static unsafe class Console
{
    private const int StandardInput = 0;
    private const int StandardOutput = 1;
    private const int StandardError = 2;
    private const int LineBufferSize = 512;

    public static Result Write(ReadOnlySpan<byte> value)
    {
        File output = OpenStandardOutput();
        return output.Write(value);
    }

    public static Result Write(ref ConsoleHandler handler) => handler.Finish();

    public static Result WriteLine(ref ConsoleHandler handler) => handler.FinishLine();

    public static Result WriteLine()
    {
        return Write("\n"u8);
    }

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

    public static File OpenStandardInput()
    {
        return new File { Handle = StandardHandle(StandardInput) };
    }

    public static File OpenStandardOutput()
    {
        return new File { Handle = StandardHandle(StandardOutput) };
    }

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
