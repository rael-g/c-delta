namespace CDelta.Driver.Tests;

public sealed class CacheUseTests
{
    private static readonly DateTime _past = DateTime.UtcNow.AddHours(-2);

    private static string Cache(params string[] keys)
    {
        string directory = Path.Combine(Directory.CreateTempSubdirectory("cdelta-use").FullName, "cache");
        Directory.CreateDirectory(directory);
        Add(directory, keys);
        return directory;
    }

    private static void Add(string directory, params string[] keys)
    {
        foreach (string key in keys)
        {
            File.WriteAllText(Path.Combine(directory, key), key);
            File.SetLastWriteTimeUtc(Path.Combine(directory, key), _past);
        }
    }

    private static string[] Names(string directory) =>
        [.. Directory.EnumerateFileSystemEntries(directory).Select(Path.GetFileName).Order(StringComparer.Ordinal)!];

    [Fact]
    public void AnEntryTheBuildDidNotUseIsDeleted()
    {
        string cache = Cache("old", "kept");
        var use = new CacheUse("Debug-x", DateTime.UtcNow);

        use.Track(cache)("kept");
        use.Prune();

        Assert.Equal(["kept"], Names(cache));
    }

    [Fact]
    public void AnotherConfigurationKeepsItsEntries()
    {
        string cache = Cache("debug", "stale");
        var debug = new CacheUse("Debug-x", DateTime.UtcNow);
        debug.Track(cache)("debug");
        debug.Prune();
        Add(cache, "release", "stale");
        var release = new CacheUse("ReleaseFast-x", DateTime.UtcNow);
        release.Track(cache)("release");

        release.Prune();

        Assert.Equal(["debug", "release"], Names(cache));
    }

    [Fact]
    public void ThePreviousBuildOfTheSameConfigurationIsReplaced()
    {
        string cache = Cache("first");
        var first = new CacheUse("Debug-x", DateTime.UtcNow);
        first.Track(cache)("first");
        first.Prune();
        Add(cache, "second");
        var second = new CacheUse("Debug-x", DateTime.UtcNow);
        second.Track(cache)("second");

        second.Prune();

        Assert.Equal(["second"], Names(cache));
    }

    [Fact]
    public void AnEntryWrittenSinceTheBuildBeganSurvives()
    {
        string cache = Cache();
        var use = new CacheUse("Debug-x", DateTime.UtcNow.AddMinutes(-1));
        File.WriteAllText(Path.Combine(cache, "concurrent"), string.Empty);

        use.Track(cache);
        use.Prune();

        Assert.Equal(["concurrent"], Names(cache));
    }

    [Fact]
    public void ADirectoryEntryIsDeletedWithItsContents()
    {
        string cache = Cache();
        Directory.CreateDirectory(Path.Combine(cache, "entry", "stubs"));
        File.WriteAllText(Path.Combine(cache, "entry", "stubs", "a"), "a");
        Directory.SetLastWriteTimeUtc(Path.Combine(cache, "entry"), _past);
        var use = new CacheUse("Debug-x", DateTime.UtcNow);

        use.Track(cache);
        use.Prune();

        Assert.Empty(Names(cache));
    }
}
