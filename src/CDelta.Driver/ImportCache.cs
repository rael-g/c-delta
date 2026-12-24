using System.Security.Cryptography;
using System.Text;

namespace CDelta.Driver;

public sealed class ImportCache(string root, Action<string>? used = null)
{
    private const string ManifestName = "manifest";
    private const string StubsDirectory = "stubs";
    private const string DeclarationsName = "declarations.ir";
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
        string manifest = Path.Combine(entry, ManifestName);
        if (!File.Exists(manifest))
        {
            return false;
        }

        foreach (string line in File.ReadAllLines(manifest))
        {
            string[] fields = line.Split(FieldSeparator, 2);
            if (fields.Length != 2 || !File.Exists(fields[1]) || Hash(File.ReadAllBytes(fields[1])) != fields[0])
            {
                return false;
            }
        }

        foreach (string name in stubNames)
        {
            string path = Path.Combine(entry, StubsDirectory, name);
            if (!File.Exists(path))
            {
                return false;
            }

            stubs[name] = File.ReadAllText(path);
        }

        return true;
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

        try
        {
            if (Directory.Exists(entry))
            {
                Directory.Delete(entry, true);
            }

            Directory.Move(temporary, entry);
        }
        catch (IOException)
        {
            Directory.Delete(temporary, true);
        }
    }
}
