using Std;

namespace Sample;

static class Asserts
{
    [Test]
    static Result Holds()
    {
        Assert.True(true).Try();
        Assert.False(false).Try();
        int? present = 4;
        Assert.True(Assert.NotNull(present).Try() == 4).Try();
        Assert.Ok(Succeeds()).Try();
        Assert.True(Assert.Ok(Counts()).Try() == 3).Try();
        return Assert.Error(Fail(Wrong.Number), Fails());
    }

    [Test]
    static Result Reports()
    {
        Assert.Ok(Fails()).Try();
        return default;
    }

    [Test]
    static Result Mismatches() => Assert.Error(Fail(Wrong.Text), Fails());

    static Result Succeeds() => default;

    static Result<int> Counts() => 3;

    static Result Fails() => Fail(Wrong.Number);
}
