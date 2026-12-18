using CDelta.Testing.Substitutes;
using Std;

[Substitute<DeviceTable>(Capacity = 2)]
partial struct FakeTable;

[Substitute<PlainTable>]
partial struct FakePlain;

static unsafe class TableTests
{
    [Test]
    static Result SlotsWithAWayBackNeedNoInit()
    {
        var fake = new FakePlain();
        fake.When.open.Returns(4);
        var session = new Session();
        Assert.Equal(4, session.Run(fake.Api(), fake.Context())).Try();
        fake.Received.open.Times(1);
        fake.Received.close.SameAs(fake.Received.open);
        Assert.Equal(3, fake.Received.open.Last().arg1).Try();
        Assert.True(fake.Received.close.Last().arg0 == fake.Context()).Try();
        Assert.True(fake.Received.open.Last().arg0 == fake.Api()).Try();
        return default;
    }

    [Test]
    static Result WayBackSlotsOfAMixedTableWork()
    {
        var fake = new FakeTable();
        fake.Init();
        fake.When.create.Returns(4);
        var allocator = new Allocator();
        Assert.Equal(4, allocator.Make(fake.Api(), 8)).Try();
        fake.Received.create.Times(1);
        fake.Received.destroy.SameAs(fake.Received.create);
        Assert.Equal(8, fake.Received.create.Last().arg1).Try();
        Assert.Equal(4, fake.Received.destroy.Last().arg1).Try();
        fake.Dispose();
        return default;
    }

    [Test]
    static Result SlotsWithoutAWayBackUseThePool()
    {
        var fake = new FakeTable();
        fake.Init();
        fake.When.count.ReturnsSequence([3, 5]);
        var allocator = new Allocator();
        Assert.Equal(3, allocator.Total(fake.Api())).Try();
        Assert.Equal(5, allocator.Total(fake.Api())).Try();
        fake.When.fetch.Does(static (ref FakeTable.fetchCall call) =>
        {
            *call.arg1 = call.arg0 * 2;
            return 0;
        });
        Assert.Equal(14, allocator.Info(fake.Api(), 7)).Try();
        fake.Received.count.Times(2);
        fake.Dispose();
        return default;
    }

    [Test]
    static Result ContextIsTheSubstitute()
    {
        var fake = new FakeTable();
        Assert.True(fake.Context() == Unsafe.AsPointer(ref fake)).Try();
        return default;
    }

    [Test]
    static Result TwoLiveSubstitutesShareThePool()
    {
        var first = new FakeTable();
        var second = new FakeTable();
        first.Init();
        second.Init();
        first.When.count.Returns(1);
        second.When.count.Returns(2);
        var allocator = new Allocator();
        Assert.Equal(1, allocator.Total(first.Api())).Try();
        Assert.Equal(2, allocator.Total(second.Api())).Try();
        first.Dispose();
        second.Dispose();
        return default;
    }

    [Test(Panics = "substitute check failed")]
    static void ExhaustedPoolPanics()
    {
        var a = new FakeTable();
        var b = new FakeTable();
        var c = new FakeTable();
        a.Init();
        b.Init();
        c.Init();
    }

    [Test(Panics = "substitute check failed")]
    static void ApiWithoutInitPanics()
    {
        var fake = new FakeTable();
        _ = fake.Api();
    }
}
