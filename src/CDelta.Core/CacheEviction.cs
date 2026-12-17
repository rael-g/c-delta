namespace CDelta.Core;

public static class CacheEviction
{
    public const string StampName = ".evicted";

    public static readonly TimeSpan UnreadLimit = TimeSpan.FromDays(30);
    public static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    public static void Run(string directory, int depth = 0)
    {
        try
        {
            string stamp = Path.Combine(directory, StampName);
            DateTime now = DateTime.UtcNow;
            if (!Directory.Exists(directory) || (File.Exists(stamp) && now - File.GetLastWriteTimeUtc(stamp) < Interval))
            {
                return;
            }

            File.WriteAllBytes(stamp, []);
            foreach (string entry in Entries(directory, depth))
            {
                if (now - LastUse(entry) > UnreadLimit)
                {
                    Delete(entry);
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    public static void Touch(string entry)
    {
        try
        {
            DateTime now = DateTime.UtcNow;
            if (Directory.Exists(entry))
            {
                Directory.SetLastWriteTimeUtc(entry, now);
            }
            else if (File.Exists(entry))
            {
                File.SetLastWriteTimeUtc(entry, now);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static IEnumerable<string> Entries(string directory, int depth)
    {
        foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
        {
            if (Path.GetFileName(entry) == StampName)
            {
                continue;
            }

            if (depth > 0 && Directory.Exists(entry))
            {
                foreach (string inner in Entries(entry, depth - 1))
                {
                    yield return inner;
                }
            }
            else
            {
                yield return entry;
            }
        }
    }

    private static DateTime LastUse(string entry) => Directory.Exists(entry)
        ? Max(Directory.GetLastWriteTimeUtc(entry), Directory.GetLastAccessTimeUtc(entry))
        : Max(File.GetLastWriteTimeUtc(entry), File.GetLastAccessTimeUtc(entry));

    private static DateTime Max(DateTime first, DateTime second) => first > second ? first : second;

    private static void Delete(string entry)
    {
        if (Directory.Exists(entry))
        {
            Directory.Delete(entry, true);
        }
        else
        {
            File.Delete(entry);
        }
    }
}
