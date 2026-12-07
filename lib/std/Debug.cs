using System.Diagnostics;

namespace Std;

/// <summary>Output and assertions for debugging.</summary>
public static unsafe class Debug
{
#if !OS_WINDOWS
    private const int StandardError = 2;
#endif

#if !OS_WINDOWS
    [DllImport("c")]
    private static extern nint write(int descriptor, byte* bytes, nuint count);
#endif

    /// <summary>Evaluates <c>condition</c> in every mode; a false one panics with <c>assertion failed</c> in Debug and ReleaseSafe and is assumed never to happen in the other modes.</summary>
    [StackTraceHidden]
    public static void Assert(bool condition)
    {
        if (!condition)
        {
            Illegal("assertion failed"u8);
        }
    }

    /// <summary>Evaluates <c>condition</c> in every mode; a false one panics with <c>assertion failed</c> and <c>message</c> in Debug and ReleaseSafe and is assumed never to happen in the other modes.</summary>
    [StackTraceHidden]
    public static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            ReadOnlySpan<byte> prefix = "assertion failed: "u8;
            ReadOnlySpan<byte> detail = message;
            int length = prefix.Length + detail.Length;
            byte* storage = stackalloc byte[length];
            var text = new Span<byte>(storage, length);
            Mem.Copy(prefix, text);
            Mem.Copy(detail, text.Slice(prefix.Length));
            Illegal(text);
        }
    }

    [StackTraceHidden]
    private static void Illegal(ReadOnlySpan<byte> message)
    {
#if MODE_DEBUG || MODE_RELEASE_SAFE
        throw Panic(message);
#else
        throw Unreachable();
#endif
    }

    /// <summary>Formats an interpolated string and writes it to standard error with one write, dropping its error.</summary>
    public static void Print(ref DebugHandler handler)
    {
        _ = handler.Finish();
    }

    /// <summary>Writes <c>text</c> to standard error with one write, dropping its error.</summary>
    public static void Print(ReadOnlySpan<byte> text)
    {
        fixed (byte* bytes = text)
        {
#if OS_WINDOWS
            uint written = 0;
            _ = Win32.WriteFile(Console.OpenStandardError().Handle, bytes, (uint)text.Length, &written, null);
#else
            _ = write(StandardError, bytes, (nuint)text.Length);
#endif
        }
    }
}

static class DebugTests
{
    [Test]
    static Result AssertOfATrueConditionDoesNothing()
    {
        Debug.Assert(true);
        Debug.Assert(true, "never shown");
        return default;
    }

    [Test]
    static Result PrintWritesToStandardErrorWithoutFailing()
    {
        Debug.Print("debug text\n"u8);
        Debug.Print(default(ReadOnlySpan<byte>));
        int value = 3;
        Debug.Print($"value {value}\n");
        return default;
    }

    [Test(Panics = "assertion failed")]
    static void AssertOfAFalseConditionPanics()
    {
        Debug.Assert(false);
    }

    [Test(Panics = "assertion failed: the reason")]
    static void AssertOfAFalseConditionShowsItsMessage()
    {
        Debug.Assert(false, "the reason");
    }
}
