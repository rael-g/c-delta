using CDelta.Core;

namespace CDelta.Core.Tests;

public sealed class CacheEvictionTests
{
    private static readonly DateTime _abandoned = DateTime.UtcNow - CacheEviction.UnreadLimit - TimeSpan.FromDays(1);
    private static readonly DateTime _recent = DateTime.UtcNow - CacheEviction.UnreadLimit + TimeSpan.FromDays(1);

    private static string Fresh() => Directory.CreateTempSubdirectory("cdelta-evict").FullName;

    private static string Entry(string directory, string name, DateTime used)
    {
        string path = Path.Combine(directory, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, name);
        File.SetLastWriteTimeUtc(path, used);
        File.SetLastAccessTimeUtc(path, used);
        return path;
    }

    private static void Stamp(string directory, TimeSpan age)
    {
        string stamp = Path.Combine(directory, CacheEviction.StampName);
        File.WriteAllBytes(stamp, []);
        File.SetLastWriteTimeUtc(stamp, DateTime.UtcNow - age);
    }

    [Fact]
    public void EntriesUnreadForTheLimitAreDeletedAndRecentOnesKept()
    {
        string directory = Fresh();
        string old = Entry(directory, "old", _abandoned);
        string fresh = Entry(directory, "fresh", _recent);

        CacheEviction.Run(directory);

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(fresh));
    }

    [Fact]
    public void ARunWithinTheIntervalOfTheLastOneDeletesNothing()
    {
        string directory = Fresh();
        Stamp(directory, TimeSpan.FromHours(1));
        string old = Entry(directory, "old", _abandoned);

        CacheEviction.Run(directory);

        Assert.True(File.Exists(old));
    }

    [Fact]
    public void ARunAfterTheIntervalDeletesAndStampsAgain()
    {
        string directory = Fresh();
        Stamp(directory, CacheEviction.Interval + TimeSpan.FromHours(1));
        string old = Entry(directory, "old", _abandoned);

        CacheEviction.Run(directory);

        Assert.False(File.Exists(old));
        Assert.True(DateTime.UtcNow - File.GetLastWriteTimeUtc(Path.Combine(directory, CacheEviction.StampName)) < TimeSpan.FromMinutes(1));
    }

    [Fact]
    public void AnEntryReadRecentlyThroughItsAccessTimeIsKept()
    {
        string directory = Fresh();
        string read = Entry(directory, "read", _abandoned);
        File.SetLastAccessTimeUtc(read, DateTime.UtcNow);

        CacheEviction.Run(directory);

        Assert.True(File.Exists(read));
    }

    [Fact]
    public void ADepthOfOneJudgesTheEntriesInsideTheSubdirectories()
    {
        string directory = Fresh();
        string old = Entry(directory, Path.Combine("o", "old"), _abandoned);
        string fresh = Entry(directory, Path.Combine("o", "fresh"), _recent);
        Directory.SetLastWriteTimeUtc(Path.Combine(directory, "o"), DateTime.UtcNow);

        CacheEviction.Run(directory, 1);

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(fresh));
        Assert.True(Directory.Exists(Path.Combine(directory, "o")));
    }

    [Fact]
    public void ADirectoryEntryIsDeletedWithItsContents()
    {
        string directory = Fresh();
        Entry(directory, Path.Combine("entry", "object"), _abandoned);
        Directory.SetLastWriteTimeUtc(Path.Combine(directory, "entry"), _abandoned);
        Directory.SetLastAccessTimeUtc(Path.Combine(directory, "entry"), _abandoned);

        CacheEviction.Run(directory);

        Assert.False(Directory.Exists(Path.Combine(directory, "entry")));
    }

    [Fact]
    public void TouchSetsTheModificationTimeOfAFileAndOfADirectory()
    {
        string directory = Fresh();
        string file = Entry(directory, "file", _abandoned);
        string inner = Path.Combine(directory, "inner");
        Directory.CreateDirectory(inner);
        Directory.SetLastWriteTimeUtc(inner, _abandoned);

        CacheEviction.Touch(file);
        CacheEviction.Touch(inner);

        Assert.True(DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < TimeSpan.FromMinutes(1));
        Assert.True(DateTime.UtcNow - Directory.GetLastWriteTimeUtc(inner) < TimeSpan.FromMinutes(1));
    }
}
