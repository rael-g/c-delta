using System.Security.Cryptography;
using System.Text;

namespace CDelta.Driver;

public sealed class ImportCache(string root, Action<string>? used = null)
{
    private const string ManifestName = "manifest";
    private const string StubsDirectory = "stubs";
    private const string DeclarationsName = "declarations.ir";
    private const string DigestsName = "digests";
    private const char FieldSeparator = '\t';

    public static string Key(IEnumerable<string> parts)
    {
        var text = new StringBuilder();
        foreach (string part in parts)
        {
            text.Append(part.Length).Append(':').Append(part).Append('\n');
        }

        return Hash(Encoding.UTF8.GetBytes(text.ToString()));
    }

    public static string Hash(byte[] data) => Convert.ToHexStringLower(SHA256.HashData(data));

    public string Declarations(string key) => File.ReadAllText(Path.Combine(root, key, DeclarationsName));

    public IEnumerable<string> Files(string key) =>
        File.ReadAllLines(Path.Combine(root, key, ManifestName)).Select(line => line.Split(FieldSeparator, 2)[1]);

    public bool TryLoad(string key, IReadOnlyList<string> stubNames, out Dictionary<string, string> stubs)
    {
        stubs = [];
        used?.Invoke(key);
        string entry = Path.Combine(root, key);
        try
        {
            var digests = File.ReadAllLines(Path.Combine(entry, DigestsName))
                .Select(line => line.Split(FieldSeparator, 2))
                .Where(fields => fields.Length == 2)
                .ToDictionary(fields => fields[1], fields => fields[0]);
            if (ReadIntact(entry, ManifestName, digests) is not { } manifest || ReadIntact(entry, DeclarationsName, digests) is null)
            {
                return false;
            }

            foreach (string line in Encoding.UTF8.GetString(manifest).Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                string[] fields = line.TrimEnd('\r').Split(FieldSeparator, 2);
                if (fields.Length != 2 || !File.Exists(fields[1]) || Hash(File.ReadAllBytes(fields[1])) != fields[0])
                {
                    return false;
                }
            }

            foreach (string name in stubNames)
            {
                if (ReadIntact(entry, StubsDirectory + "/" + name, digests) is not { } stub)
                {
                    return false;
                }

                stubs[name] = Encoding.UTF8.GetString(stub);
            }

            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }

    private static byte[]? ReadIntact(string entry, string name, Dictionary<string, string> digests)
    {
        byte[] data = File.ReadAllBytes(Path.Combine(entry, name));
        return digests.TryGetValue(name, out string? digest) && Hash(data) == digest ? data : null;
    }

    public void Store(string key, IEnumerable<string> openedFiles, IReadOnlyDictionary<string, string> stubs, string declarations)
    {
        used?.Invoke(key);
        string entry = Path.Combine(root, key);
        string temporary = Path.Combine(root, key + ".tmp-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(temporary, StubsDirectory));
        File.WriteAllLines(
            Path.Combine(temporary, ManifestName),
            openedFiles.Where(File.Exists).Select(file => Hash(File.ReadAllBytes(file)) + FieldSeparator + file));
        File.WriteAllText(Path.Combine(temporary, DeclarationsName), declarations);
        foreach ((string name, string text) in stubs)
        {
            File.WriteAllText(Path.Combine(temporary, StubsDirectory, name), text);
        }

        string[] contents = [ManifestName, DeclarationsName, .. stubs.Keys.Select(name => StubsDirectory + "/" + name)];
        File.WriteAllLines(
            Path.Combine(temporary, DigestsName),
            contents.Select(name => Hash(File.ReadAllBytes(Path.Combine(temporary, name))) + FieldSeparator + name));

        try
        {
            if (Directory.Exists(entry))
            {
                Directory.Delete(entry, true);
            }

            Directory.Move(temporary, entry);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Directory.Delete(temporary, true);
        }
    }
}
