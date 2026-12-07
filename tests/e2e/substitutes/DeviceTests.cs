using CDelta.Testing.Substitutes;
using Std;

[Substitute<IDevice>]
partial struct FakeDevice;

static class DeviceTests
{
    [Test]
    static Result AnswersDefaultUntilConfigured()
    {
        var device = new FakeDevice();
        var renderer = new Renderer<FakeDevice>();
        Assert.Equal(0, renderer.Upload(ref device, 8)).Try();
        device.Received.CreateBuffer.Times(1);
        return default;
    }

    [Test]
    static Result ReturnsAndMatchers()
    {
        var device = new FakeDevice();
        device.When.CreateBuffer.Returns(5);
        device.When.CreateBuffer.With(static (in FakeDevice.CreateBufferCall c) => c.size == 9).Returns(6);
        var renderer = new Renderer<FakeDevice>();
        Assert.Equal(5, renderer.Upload(ref device, 8)).Try();
        Assert.Equal(6, renderer.Upload(ref device, 9)).Try();
        Assert.Equal(Renderer<FakeDevice>.RefusedSize, renderer.Upload(ref device, 128)).Try();
        device.Received.CreateBuffer.Times(2);
        device.Received.CreateBuffer.AtLeast(1);
        device.Received.CreateBuffer.With(static (in FakeDevice.CreateBufferCall c) => c.size == 9).Times(1);
        device.Received.DestroyBuffer.SameAs(device.Received.CreateBuffer);
        Assert.Equal(9, device.Received.CreateBuffer.Last().size).Try();
        Assert.Equal(8, device.Received.CreateBuffer[0].size).Try();
        return default;
    }

    [Test]
    static Result SequenceRepeatsItsLastValue()
    {
        var device = new FakeDevice();
        var renderer = new Renderer<FakeDevice>();
        device.When.CreateBuffer.ReturnsSequence([1, 2, 3]);
        Assert.Equal(1, renderer.Upload(ref device, 1)).Try();
        Assert.Equal(2, renderer.Upload(ref device, 1)).Try();
        Assert.Equal(3, renderer.Upload(ref device, 1)).Try();
        Assert.Equal(3, renderer.Upload(ref device, 1)).Try();
        return default;
    }

    [Test]
    static Result HandlerSetsOutParameters()
    {
        var device = new FakeDevice();
        var renderer = new Renderer<FakeDevice>();
        device.When.Query.Does(static (ref FakeDevice.QueryCall call) =>
        {
            call.info = call.id * 10;
            return true;
        });
        Assert.Equal(40, renderer.Describe(ref device, 4)).Try();
        device.When.Query.With(static (in FakeDevice.QueryCall c) => c.id == 0).Returns(false);
        Assert.Equal(Renderer<FakeDevice>.RefusedSize, renderer.Describe(ref device, 0)).Try();
        return default;
    }

    [Test]
    static Result OverloadsKeepTheirOwnSlots()
    {
        var device = new FakeDevice();
        device.When.Draw2.Returns(3);
        Assert.Equal(0, device.Draw(1)).Try();
        Assert.Equal(3, device.Draw(1, 2)).Try();
        device.Received.Draw.Times(1);
        device.Received.Draw2.Times(1);
        return default;
    }

    [Test]
    static Result InterfaceValueReachesReferenceParameters()
    {
        var device = new FakeDevice();
        device.When.Query.Does(static (ref FakeDevice.QueryCall call) =>
        {
            call.info = call.id + 1;
            return true;
        });
        var view = Interface<IDevice>.Of(ref device);
        Assert.True(view.Query(5, out int info)).Try();
        Assert.Equal(6, info).Try();
        return default;
    }

    [Test]
    static void CallsAreOrderedAcrossSlots()
    {
        var device = new FakeDevice();
        var renderer = new Renderer<FakeDevice>();
        renderer.Upload(ref device, 1);
        Substitutes.InOrder([device.Received.CreateBuffer.Order, device.Received.DestroyBuffer.Order]);
    }

    [Test(Panics = "substitute check failed")]
    static void FailedChecksPanic()
    {
        var device = new FakeDevice();
        device.Received.CreateBuffer.Times(2);
    }

    [Test(Panics = "substitute check failed")]
    static void IndexWithoutCallsPanics()
    {
        var device = new FakeDevice();
        _ = device.Received.CreateBuffer[0];
    }

    [Test(Panics = "substitute check failed")]
    static void LastWithoutCallsPanics()
    {
        var device = new FakeDevice();
        _ = device.Received.CreateBuffer.Last();
    }
}
