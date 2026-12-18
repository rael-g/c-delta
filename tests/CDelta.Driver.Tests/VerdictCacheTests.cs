namespace CDelta.Driver.Tests;

public sealed class VerdictCacheTests
{
    private const string Key = "content";
    private const string Version = "cdc-test";
    private static readonly string[] _errors = ["a.cs(1,1): error CS0001: first\nsecond line", "b.cs(2,3): error CS0002: other"];

    [Fact]
    public void AWrittenVerdictIsReadBackExactly()
    {
        var cache = new VerdictCache(Root(), Version);

        cache.Write(Key, _errors);

        Assert.Equal(_errors, cache.TryRead(Key));
    }

    [Fact]
    public void ACleanVerdictIsAnEmptyListNotAMiss()
    {
        var cache = new VerdictCache(Root(), Version);

        cache.Write(Key, []);

        Assert.Empty(cache.TryRead(Key)!);
    }

    [Fact]
    public void AnUnknownKeyOrAnotherCompilerVersionIsAMiss()
    {
        string root = Root();
        new VerdictCache(root, Version).Write(Key, _errors);

        Assert.Null(new VerdictCache(root, Version).TryRead("other"));
        Assert.Null(new VerdictCache(root, "cdc-next").TryRead(Key));
    }

    [Theory]
    [InlineData("")]
    [InlineData("no header")]
    [InlineData("0000\n[\"changed\"]")]
    public void ADamagedEntryIsAMissAndTheNextWriteReplacesIt(string damaged)
    {
        string root = Root();
        var cache = new VerdictCache(root, Version);
        cache.Write(Key, _errors);
        string entry = Directory.EnumerateFiles(root).Single();
        File.WriteAllText(entry, damaged);

        Assert.Null(cache.TryRead(Key));
        cache.Write(Key, _errors);

        Assert.Equal(_errors, cache.TryRead(Key));
        Assert.Single(Directory.EnumerateFiles(root));
    }

    [Fact]
    public void AHitSetsTheModificationTimeForEviction()
    {
        string root = Root();
        var cache = new VerdictCache(root, Version);
        cache.Write(Key, _errors);
        string entry = Directory.EnumerateFiles(root).Single();
        File.SetLastWriteTimeUtc(entry, DateTime.UtcNow.AddDays(-40));

        cache.TryRead(Key);

        Assert.True(DateTime.UtcNow - File.GetLastWriteTimeUtc(entry) < TimeSpan.FromMinutes(5));
    }

    [Fact]
    public void TheUserCachesListAndCleanTheVerdicts()
    {
        string cache = Path.Combine(Root(), "home");
        string? Environment(string name) => name == "CDELTA_CACHE_DIR" ? cache : null;
        new VerdictCache(BuildPaths.DependencyVerdicts(Environment), Version).Write(Key, _errors);

        CacheEntry listed = CacheDirectories.User(Environment).Single(entry => entry.Name == "verdicts");
        Assert.True(listed.Size > 0);
        CacheDirectories.Clean([listed]);

        Assert.Equal(0, listed.Size);
    }

    private static string Root() => Directory.CreateTempSubdirectory("cdelta-verdicts").FullName;
}
