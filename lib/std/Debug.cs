using System.Diagnostics;

namespace Std;

public static unsafe class Debug
{
#if !OS_WINDOWS
    private const int StandardError = 2;
#endif

#if !OS_WINDOWS
    [DllImport("c")]
    private static extern nint write(int descriptor, byte* bytes, nuint count);
#endif

    [StackTraceHidden]
    public static void Assert(bool condition)
    {
        if (!condition)
        {
            Illegal("assertion failed"u8);
        }
    }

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

    public static void Print(ref DebugHandler handler)
    {
        _ = handler.Finish();
    }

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
