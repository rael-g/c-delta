using Std;

namespace Sample;

static class Asserts
{
    [Test]
    static void Holds()
    {
        Assert.True(true);
        Assert.False(false);
        int? present = 4;
        Assert.True(Assert.NotNull(present) == 4);
        Assert.Ok(Succeeds());
        Assert.True(Assert.Ok(Counts()) == 3);
        Assert.Error(Fail(Wrong.Number), Fails());
    }

    [Test]
    static void Reports() => Assert.Ok(Fails());

    [Test]
    static void Mismatches() => Assert.Error(Fail(Wrong.Text), Fails());

    static Result Succeeds() => default;

    static Result<int> Counts() => 3;

    static Result Fails() => Fail(Wrong.Number);
}
