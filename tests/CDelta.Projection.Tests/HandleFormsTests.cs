using CDelta.Tests;

namespace CDelta.Projection.Tests;

public sealed class HandleFormsTests
{
    private static readonly Fixture _handles = new(
        "handles",
        "Handles",
        ["handles.h"],
        [],
        """
        hd_key_main ann.borrowed(scope: static)
        hd_cb.1 ann.borrowed(scope: call)
        hd_each.user ann.context(callback: fn, index: 0, scope: call)
        hd_box_new ann.owned(release: hd_box_free)
        hd_box_peek ann.borrowed(scope: static)
        hd_count.keys ann.sequence(count: count)
        """,
        "prefix hd_",
        [Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Projection.Tests", "Headers")]);

    [Fact]
    public void AnOpaqueTypeBorrowedAndNeverOwnedIsAHandle()
    {
        ProjectionAnalysis analysis = _handles.Run();
        OwnerInfo key = analysis.Owners[analysis.OwnerOf("hd_key")];
        Assert.True(key.IsHandle);
        Assert.False(analysis.Owners[analysis.OwnerOf("hd_box")].IsHandle);
        Assert.Equal(analysis.OwnerOf("hd_key"), analysis.Functions.Single(function => function.Key == "hd_key_drop").Receiver);
        Assert.Equal(ReturnRole.Owned, analysis.Functions.Single(function => function.Key == "hd_key_main").Return);
        FunctionShape peek = analysis.Functions.Single(function => function.Key == "hd_box_peek");
        Assert.Equal((ReturnRole.Owned, "BoxHandle"), (peek.Return, analysis.OwnerName(peek.ReturnOwner)));
    }

    [Fact]
    public void AHandleHandedToACallbackIsTheHandle()
    {
        ProjectionAnalysis analysis = _handles.Run();
        CallbackParamShape parameter = analysis.Functions.Single(function => function.Key == "hd_each").Params.Single(item => item.Role == ParamRole.Callback).CallbackParams![1];
        Assert.Equal((CallbackParamRole.Handle, analysis.OwnerOf("hd_key")), (parameter.Role, parameter.Owner));
    }

    [Fact]
    public void ASequenceOfPointersToAHandleIsOfHandles()
    {
        ProjectionAnalysis analysis = _handles.Run();
        FunctionShape count = analysis.Functions.Single(function => function.Key == "hd_count");
        Assert.True(count.IsProjected, count.Refusal);
        Assert.Equal(ParamRole.Sequence, count.Params[0].Role);
    }
}
