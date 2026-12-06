namespace CDelta.Driver.Tests;

public sealed class SurfaceDiffTests
{
    [Fact]
    public void EqualSurfacesHaveNoDifference()
    {
        Assert.Equal(string.Empty, SurfaceDiff.Between("a\nb\n", "a\nb\n"));
    }

    [Fact]
    public void ShowsRemovedAndAddedLinesInOrder()
    {
        Assert.Equal("- b\n+ x\n", SurfaceDiff.Between("a\nb\nc\n", "a\nx\nc\n"));
    }

    [Fact]
    public void ShowsAReordering()
    {
        Assert.NotEqual(string.Empty, SurfaceDiff.Between("a\nb\n", "b\na\n"));
    }

    [Fact]
    public void ShowsALineAddedAtTheEndAndAMissingFile()
    {
        Assert.Equal("+ a\n+ b\n", SurfaceDiff.Between(string.Empty, "a\nb\n"));
    }
}
