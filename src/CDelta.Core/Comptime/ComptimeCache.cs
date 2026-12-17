using System.Security.Cryptography;

namespace CDelta.Core.Comptime;

internal sealed class ComptimeCache(string directory)
{
    private const string PartialSuffix = ".partial";
    private const string LockSuffix = ".lock";

    private static readonly TimeSpan _lockRetry = TimeSpan.FromMilliseconds(50);

    public void Evict() => CacheEviction.Run(directory);

    public IDisposable? Lock(string key)
    {
        string path = Path.Combine(directory, key + LockSuffix);
        while (true)
        {
            try
            {
                Directory.CreateDirectory(directory);
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (File.Exists(path))
            {
                Thread.Sleep(_lockRetry);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    public byte[]? Read(string key)
    {
        try
        {
            string path = Path.Combine(directory, key);
            if (!File.Exists(path))
            {
                return null;
            }

            byte[] entry = File.ReadAllBytes(path);
            if (entry.Length < SHA256.HashSizeInBytes)
            {
                return null;
            }

            byte[] payload = entry[SHA256.HashSizeInBytes..];
            if (!SHA256.HashData(payload).AsSpan().SequenceEqual(entry.AsSpan(0, SHA256.HashSizeInBytes)))
            {
                return null;
            }

            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            return payload;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Write(string key, byte[] payload)
    {
        try
        {
            Directory.CreateDirectory(directory);
            string partial = Path.Combine(directory, Path.GetRandomFileName() + PartialSuffix);
            File.WriteAllBytes(partial, [.. SHA256.HashData(payload), .. payload]);
            File.Move(partial, Path.Combine(directory, key), true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }
}
