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

    static unsafe void Say(ReadOnlySpan<byte> text)
    {
        fixed (byte* pointer = text) Puts(pointer);
    }

    static class Parsing
    {
        [Test]
        static void Passes()
        {
            Say("written while passing"u8);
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
    }

#if TEST
    [Test]
    static void Panics()
    {
        Say("written before panicking"u8);
        throw Panic("boom"u8);
    }
#endif
}
