using CDelta.Testing.Substitutes;
using Std;

[Import("device.h")]
static unsafe partial class Native
{
}

[Substitute<Native.CDevice>(Capacity = 2)]
partial struct FakeNative;

static unsafe class ImportedTableTests
{
    [Test]
    static Result ImportedTableIsSubstituted()
    {
        var fake = new FakeNative();
        fake.Init();
        fake.When.open.Returns(9);
        fake.When.total.ReturnsSequence([2, 4]);
        fake.When.fetch.Does(static (ref FakeNative.fetchCall call) =>
        {
            *call.arg1 = call.arg0 + 100;
            return 0;
        });
        Native.CDevice* api = fake.Api();
        Assert.Equal(9, api->open(api, 16)).Try();
        api->close(api, 9);
        Assert.Equal(2, api->total()).Try();
        Assert.Equal(4, api->total()).Try();
        int info = 0;
        Assert.Equal(0, api->fetch(7, &info)).Try();
        Assert.Equal(107, info).Try();
        fake.Received.open.Times(1);
        fake.Received.close.SameAs(fake.Received.open);
        Assert.Equal(16, fake.Received.open.Last().arg1).Try();
        fake.Dispose();
        return default;
    }
}
