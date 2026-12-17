using CDelta.Core;

namespace CDelta.Driver;

public static class CacheDirectories
{
    private const int ZigEntryDepth = 1;

    public static void EvictUnread(Func<string, string?> environment)
    {
        CacheEviction.Run(BuildPaths.FilesRoot(environment));
        CacheEviction.Run(BuildPaths.ZigGlobal(environment), ZigEntryDepth);
    }
}
