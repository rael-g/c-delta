using CDelta.Driver;
using CDelta.Frontend.C;

namespace CDelta.Driver.Tests;

public sealed class ImportCacheTests
{
    private static (string Directory, string Header) Workspace()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-cache").FullName;
        string header = Path.Combine(directory, "api.h");
        File.WriteAllText(header, "int api(void);\n");
        return (directory, header);
    }

    [Fact]
    public void AnEntryIsAHitWhileEveryOpenedFileKeepsItsHash()
    {
        (string directory, string header) = Workspace();
        var cache = new ImportCache(Path.Combine(directory, "imports-cache"));
        string key = ImportCache.Key(["clang", "x86_64", "include:/usr/include"]);

        cache.Store(key, [header], new Dictionary<string, string> { ["Api.g.cs"] = "stub text" }, "declarations");

        Assert.True(cache.TryLoad(key, ["Api.g.cs"], out Dictionary<string, string> stubs));
        Assert.Equal("stub text", stubs["Api.g.cs"]);
    }

    [Fact]
    public void AChangedHeaderIsAMissAndTheNextStoreReplacesTheEntry()
    {
        (string directory, string header) = Workspace();
        var cache = new ImportCache(Path.Combine(directory, "imports-cache"));
        string key = ImportCache.Key(["clang"]);
        cache.Store(key, [header], new Dictionary<string, string> { ["Api.g.cs"] = "old" }, "declarations");

        File.AppendAllText(header, "int more(void);\n");

        Assert.False(cache.TryLoad(key, ["Api.g.cs"], out _));
        cache.Store(key, [header], new Dictionary<string, string> { ["Api.g.cs"] = "new" }, "declarations");
        Assert.True(cache.TryLoad(key, ["Api.g.cs"], out Dictionary<string, string> stubs));
        Assert.Equal("new", stubs["Api.g.cs"]);
    }

    [Theory]
    [InlineData("manifest")]
    [InlineData("declarations.ir")]
    [InlineData("stubs/Api.g.cs")]
    public void AnEntryWithAnEmptyFileIsAMissAndTheNextStoreReplacesIt(string file) =>
        ADamagedEntryIsRebuilt(path => File.WriteAllText(path, string.Empty), file);

    [Theory]
    [InlineData("manifest")]
    [InlineData("declarations.ir")]
    [InlineData("stubs/Api.g.cs")]
    public void AnEntryWithAFileThatCannotBeReadIsAMissAndTheNextStoreReplacesIt(string file) =>
        ADamagedEntryIsRebuilt(
            path =>
            {
                File.Delete(path);
                Directory.CreateDirectory(path);
            },
            file);

    private static void ADamagedEntryIsRebuilt(Action<string> damage, string file)
    {
        (string directory, string header) = Workspace();
        string root = Path.Combine(directory, "imports-cache");
        var cache = new ImportCache(root);
        string key = ImportCache.Key(["clang"]);
        var stored = new Dictionary<string, string> { ["Api.g.cs"] = "stub text" };
        cache.Store(key, [header], stored, "declarations");

        damage(Path.Combine(root, key, file));

        Assert.False(cache.TryLoad(key, ["Api.g.cs"], out _));
        cache.Store(key, [header], stored, "declarations");
        Assert.True(cache.TryLoad(key, ["Api.g.cs"], out _));
        Assert.Equal("declarations", cache.Declarations(key));
    }

    [Fact]
    public void TheKeyDependsOnEveryPart()
    {
        Assert.NotEqual(ImportCache.Key(["a", "b"]), ImportCache.Key(["a", "c"]));
        Assert.NotEqual(ImportCache.Key(["ab", "c"]), ImportCache.Key(["a", "bc"]));
    }

    [Fact]
    public void NoTemporaryDirectoryIsLeftBehind()
    {
        (string directory, string header) = Workspace();
        string root = Path.Combine(directory, "imports-cache");
        new ImportCache(root).Store(ImportCache.Key(["k"]), [header], new Dictionary<string, string>(), "declarations");

        Assert.All(Directory.GetDirectories(root), entry => Assert.DoesNotContain(".tmp-", entry, StringComparison.Ordinal));
    }

    [Fact]
    public void TheKeyChangesWithTheVersionOfTheCompiler()
    {
        var options = new ReadOptions("x86_64-linux-gnu", [], [], []);
        string Key(string version) => ImportCache.Key(BuildPipeline.CacheKeyParts([], [], options, version));

        Assert.NotEqual(Key("0.1.0+a"), Key("0.1.0+b"));
        Assert.Equal(Key("0.1.0+a"), Key("0.1.0+a"));
    }
}
