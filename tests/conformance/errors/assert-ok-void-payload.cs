using CDelta;
using Std;

static class Program
{
    static Result<Void, CollectionError> Nothing() => default;

    static Result<Void, CollectionError> Full() => CollectionError.CapacityExceeded;

    static Result Check()
    {
        Assert.Ok(Nothing()).Try();
        return Assert.Error(CollectionError.CapacityExceeded, Full());
    }

    static int Main() => Check().IsError ? 1 : 0;
}
