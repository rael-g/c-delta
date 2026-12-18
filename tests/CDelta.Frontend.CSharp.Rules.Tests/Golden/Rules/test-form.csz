using CDelta;

static class Tests
{
    [Test]
    static void Passes()
    {
    }

    [Test]
    static Result Fails() => default;

    [Test]
    static int Counts() => 1;

    [Test]
    static void Takes(int value)
    {
    }
}

struct Holder
{
    [Test]
    public void Instance()
    {
    }
}

static class Generic<T>
{
    [Test]
    static void Nested()
    {
    }
}

static class Others
{
    [Test]
    static void Open<T>()
    {
    }

    static void Host()
    {
        [Test]
        static void Local()
        {
        }

        Local();
    }
}
