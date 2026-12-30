using System.Security.Cryptography;
using System.Text;

namespace CDelta.Driver;

internal static class ContentHash
{
    private const string Prefix = "sha256-";
    private const UnixFileMode Execute = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

    public static string Of(string root, IReadOnlySet<string>? executables = null)
    {
        var lines = new List<(byte[] Path, string Line)>();
        Add(new DirectoryInfo(root), string.Empty, executables, lines);
        lines.Sort((left, right) => left.Path.AsSpan().SequenceCompareTo(right.Path));
        string listing = string.Concat(lines.Select(entry => entry.Line));
        return Prefix + Digest(Encoding.UTF8.GetBytes(listing));
    }

    private static void Add(DirectoryInfo directory, string prefix, IReadOnlySet<string>? executables, List<(byte[] Path, string Line)> lines)
    {
        foreach (FileSystemInfo entry in directory.EnumerateFileSystemInfos("*", new EnumerationOptions { AttributesToSkip = 0 }))
        {
            string path = prefix + entry.Name;
            if (entry.LinkTarget is { } target)
            {
                lines.Add(Line("l", Digest(Encoding.UTF8.GetBytes(target)), path));
            }
            else if (entry is DirectoryInfo nested)
            {
                Add(nested, path + "/", executables, lines);
            }
            else
            {
                bool executable = executables?.Contains(path) ?? (!OperatingSystem.IsWindows() && (entry.UnixFileMode & Execute) != 0);
                using FileStream stream = File.OpenRead(entry.FullName);
                lines.Add(Line(executable ? "x" : "f", Convert.ToHexStringLower(SHA256.HashData(stream)), path));
            }
        }
    }

    private static (byte[] Path, string Line) Line(string kind, string digest, string path) =>
        (Encoding.UTF8.GetBytes(path), kind + " " + digest + " " + path + "\n");

    private static string Digest(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));
}
