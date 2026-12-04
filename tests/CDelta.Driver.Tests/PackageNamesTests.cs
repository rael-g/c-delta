namespace CDelta.Driver.Tests;

public sealed class PackageNamesTests
{
    [Theory]
    [InlineData("my-lib.core_2", true)]
    [InlineData("2d", false)]
    [InlineData("_hidden", false)]
    [InlineData("my lib", false)]
    [InlineData("", false)]
    public void ValidatesNames(string name, bool valid) => Assert.Equal(valid, PackageNames.IsValid(name));

    [Theory]
    [InlineData("my tool", "my_tool")]
    [InlineData("naïve", "na_ve")]
    [InlineData("2d", null)]
    [InlineData("(x)", null)]
    public void DerivesNames(string stem, string? name) => Assert.Equal(name, PackageNames.Derive(stem));

    [Fact]
    public void NamesTheTypeAfterTheParts() => Assert.Equal("MyLibCore2", PackageNames.TypeName("my-lib.core_2"));
}
