using CDelta;

namespace Sample;

public enum Wrong
{
    Number,
}

static class Program
{
    static int Main() => 7;

    static class Parsing
    {
        [Test]
        static void Passes()
        {
            if (!Builtin.IsTest) throw Panic("not a test build"u8);
        }

        [Test]
        static Result Fails() => Fail(Wrong.Number);

        [Test]
        static Result<int> Counts() => 3;
    }

#if TEST
    [Test]
    static void Panics() => throw Panic("boom"u8);
#endif
}
