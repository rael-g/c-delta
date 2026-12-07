using CDelta;
using Std;

static class Program
{
    static string? Find(bool present) => present ? "text" : null;

    static Result Check()
    {
        Assert.Null(Find(false)).Try();
        return Assert.Equal("text", Assert.NotNull(Find(true)).Try());
    }

    static int Main() => Check().IsError ? 1 : 0;
}
