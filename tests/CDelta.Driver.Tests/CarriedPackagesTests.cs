namespace CDelta.Driver.Tests;

public sealed class CarriedPackagesTests
{
    [Fact]
    public void TheNearestRootsVersionIsTheOneEveryRootGets()
    {
        var carried = new CarriedPackages();

        Assert.Null(carried.Offer("Shapes", "/cache/shapes/1.0/", "1.0", 2));
        Assert.Null(carried.Offer("Shapes", "/cache/shapes/2.0/", "2.0", 1));
        Assert.Null(carried.Offer("Shapes", "/cache/shapes/3.0/", "3.0", 3));

        Assert.Equal("/cache/shapes/2.0/", carried.Paths["Shapes"]);
        Assert.Equal("2.0", carried.Versions["Shapes"]);
    }

    [Fact]
    public void TwoVersionsAtTheSameMinimumDistanceDisagree()
    {
        var carried = new CarriedPackages();
        carried.Offer("Shapes", "/cache/shapes/1.0/", "1.0", 1);

        Assert.NotNull(carried.Offer("Shapes", "/cache/shapes/2.0/", "2.0", 1));
    }

    [Fact]
    public void TheSameVersionFromTwoRootsAgrees()
    {
        var carried = new CarriedPackages();
        carried.Offer("Shapes", "/cache/shapes/1.0/", "1.0", 1);

        Assert.Null(carried.Offer("Shapes", "/cache/shapes/1.0/", "1.0", 1));
    }

    [Fact]
    public void DistancesFollowTheDependenciesOfTheAssets()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "{\"targets\":{\"net10.0\":{\"A/1.0.0\":{\"dependencies\":{\"B\":\"1.0.0\"}},\"B/1.0.0\":{\"dependencies\":{\"C\":\"1.0.0\"}},\"C/1.0.0\":{}}}}");

            IReadOnlyDictionary<string, int> distances = PackageAssets.Distances(file, ["A"]);

            Assert.Equal(1, distances["A"]);
            Assert.Equal(2, distances["B"]);
            Assert.Equal(3, distances["C"]);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
