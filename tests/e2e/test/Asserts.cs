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
        Assert.Ok(Typed()).Try();
        Assert.Error(Wrong.Text, Refused()).Try();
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

    static Result<int, Wrong> Typed() => 5;

    static Result<int, Wrong> Refused() => Wrong.Text;

    static Result Succeeds() => default;

    static Result<int> Counts() => 3;

    static Result Fails() => Fail(Wrong.Number);

    [Test]
    static Result Unequal()
    {
        int? nothing = null;
        Assert.Equal(7, 7).Try();
        Assert.NotEqual("left", "right").Try();
        Assert.Null(nothing).Try();
        _ = Assert.NotEqual(5, 5);
        int? something = 9;
        _ = Assert.Null(something);
        Assert.Equal("left", "right").Try();
        return default;
    }
}
