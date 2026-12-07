using CDelta.Testing.Substitutes;
using Std;

static partial class NestedTests
{
    [Substitute<IDevice>]
    partial struct FakeNested;

    [Test]
    static Result NestedSubstituteWorks()
    {
        var device = new FakeNested();
        device.When.CreateBuffer.Returns(3);
        var renderer = new Renderer<FakeNested>();
        Assert.Equal(3, renderer.Upload(ref device, 4)).Try();
        device.Received.CreateBuffer.Times(1);
        return default;
    }
}
