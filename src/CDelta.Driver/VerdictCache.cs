using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using CDelta.Core;
using CDelta.Frontend.CSharp;

namespace CDelta.Driver;

/// <summary>Keeps the errors of a source package in the user's cache, by the SHA-256 of its content and of the compiler.</summary>
public sealed class VerdictCache(string root, string compilerVersion) : IVerdictStore
{
    private const string TemporarySuffix = ".tmp-";
    private const char HeaderSeparator = '\n';

    public IReadOnlyList<string>? TryRead(string key)
    {
        string path = PathOf(key);
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            string text = File.ReadAllText(path, Encoding.UTF8);
            int split = text.IndexOf(HeaderSeparator);
            if (split < 0)
            {
                return null;
            }

            string body = text[(split + 1)..];
            if (text[..split] != Hash(body))
            {
                return null;
            }

            string[]? errors = JsonSerializer.Deserialize<string[]>(body);
            if (errors is null)
            {
                return null;
            }

            CacheEviction.Touch(path);
            return errors;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    public void Write(string key, IReadOnlyList<string> errors)
    {
        string path = PathOf(key);
        string temporary = path + TemporarySuffix + Guid.NewGuid().ToString("N");
        try
        {
            Directory.CreateDirectory(root);
            string body = JsonSerializer.Serialize(errors);
            File.WriteAllText(temporary, Hash(body) + HeaderSeparator + body, new UTF8Encoding(false));
            File.Move(temporary, path, true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            try
            {
                File.Delete(temporary);
            }
            catch (Exception inner) when (inner is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private string PathOf(string key) =>
        Path.Combine(root, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(compilerVersion + HeaderSeparator + key))));

    private static string Hash(string body) => ImportCache.Hash(Encoding.UTF8.GetBytes(body));
}
