using System.Runtime.CompilerServices;

namespace Std;

public static unsafe class Assert
{
    public static void True(bool condition, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (!condition)
        {
            throw Panic("expected true"u8, file, line);
        }
    }

    public static void False(bool condition, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (condition)
        {
            throw Panic("expected false"u8, file, line);
        }
    }

    public static T NotNull<T>(T? value, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0) where T : struct
    {
        if (value is not { } present)
        {
            throw Panic("expected a value, got null"u8, file, line);
        }

        return present;
    }

    public static void Error(Error expected, Result result, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (!result.IsError)
        {
            ExpectedError(expected.Name, file, line);
        }

        SameError(expected.Name, result.Error.Name, file, line);
    }

    public static void Error<T>(Error expected, Result<T> result, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (!result.IsError)
        {
            ExpectedError(expected.Name, file, line);
        }

        SameError(expected.Name, result.Error.Name, file, line);
    }

    public static void Ok(Result result, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (result.IsError)
        {
            UnexpectedError(result.Error.Name, file, line);
        }
    }

    public static T Ok<T>(Result<T> result, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (result.IsError)
        {
            UnexpectedError(result.Error.Name, file, line);
        }

        return result.Value;
    }

    private static void SameError(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string file, int line)
    {
        if (!Mem.Eql(expected, actual))
        {
            Report("expected error "u8, expected, ", got error "u8, actual, file, line);
        }
    }

    private static void ExpectedError(ReadOnlySpan<byte> expected, string file, int line) =>
        Report("expected error "u8, expected, ", got ok"u8, ""u8, file, line);

    private static void UnexpectedError(ReadOnlySpan<byte> actual, string file, int line) =>
        Report("expected ok, got error "u8, actual, ""u8, ""u8, file, line);

    private static void Report(
        ReadOnlySpan<byte> first,
        ReadOnlySpan<byte> second,
        ReadOnlySpan<byte> third,
        ReadOnlySpan<byte> fourth,
        string file,
        int line)
    {
        int length = first.Length + second.Length + third.Length + fourth.Length;
        byte* storage = stackalloc byte[length];
        var message = new Span<byte>(storage, length);
        Mem.Copy(first, message);
        Mem.Copy(second, message.Slice(first.Length));
        Mem.Copy(third, message.Slice(first.Length + second.Length));
        Mem.Copy(fourth, message.Slice(first.Length + second.Length + third.Length));
        throw Panic(message, file, line);
    }
}
