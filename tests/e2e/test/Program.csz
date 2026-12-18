using System.Runtime.InteropServices;
using CDelta;

namespace Sample;

public enum Wrong
{
    Number,
    Text,
}

static class Program
{
    static int Main() => 7;

    [DllImport("c", EntryPoint = "puts")]
    static extern unsafe int Puts(byte* text);

    [DllImport("c", EntryPoint = "printf")]
    static extern unsafe void Print(byte* text);

    [DllImport("c", EntryPoint = "strcmp")]
    static extern unsafe long Compare(byte* left, byte* right);

    static unsafe void Say(ReadOnlySpan<byte> text)
    {
        fixed (byte* pointer = text) Puts(pointer);
    }

    static class Parsing
    {
        [Test]
        static unsafe void Passes()
        {
            Say("written while passing"u8);
            fixed (byte* format = ""u8)
            {
                Print(format);
                if (Compare(format, format) != 0) throw Panic("unequal"u8);
            }
            if (!Builtin.IsTest) throw Panic("not a test build"u8);
        }

        [Test]
        static Result Fails()
        {
            Say("written before failing"u8);
            return Fail(Wrong.Number);
        }

        [Test]
        static Result<int> Counts() => 3;

        [Test(Panics = "stop")]
        static void Skipped() => throw Panic("stop here"u8);
    }

#if TEST
    [Test]
    static void Panics()
    {
        Say("written before panicking"u8);
        throw Panic("boom"u8);
    }

    [Test(Panics = "oom")]
    static void PanicsAsExpected() => throw Panic("boom"u8);

    [Test(Panics = "absent")]
    static void PanicsWithOtherText() => throw Panic("boom"u8);

    [Test(Panics = "boom")]
    static void DoesNotPanic() => Say("written without panicking"u8);
#endif
}
