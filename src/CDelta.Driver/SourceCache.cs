using System.Buffers;
using System.IO.Compression;
using System.Text.RegularExpressions;
using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Driver;

internal static partial class SourceCache
{
    private const string GitPrefix = "git+";
    private const string GitMetadata = ".git";
    private const string ZipExtension = ".zip";
    private const char CommitSeparator = '#';
    private const string BranchRefs = "+refs/heads/*:refs/remotes/origin/*";
    private const string TagRefs = "+refs/tags/*:refs/tags/*";
    private const string ExecutableMode = "100755 ";
    private const string CurrentDirectory = ".";
    private const string CurrentPrefix = "./";
    private const string HardLinkMark = " link to ";
    private const char RegularEntry = '-';
    private const char HardLinkEntry = 'h';
    private const int ModeLength = 10;
    private const int ZipModeShift = 16;
    private const UnixFileMode Execute = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

    private static readonly string[] _tarExtensions = [".tar.gz", ".tar.xz"];
    private static readonly SearchValues<char> _executeMarks = SearchValues.Create("xst");
    private static readonly Dictionary<string, string> _listingLocale = new() { ["LC_ALL"] = "C.UTF-8" };

    public static string? Fetch(IProcessRunner runner, SourceReference reference, string referrer, Func<string, string?> environment, DiagnosticBag diagnostics)
    {
        if (reference.Hash is not { } hash || !HashSpelling().IsMatch(hash))
        {
            Report(diagnostics, DiagnosticCode.CD0001, referrer, "the SourceReference " + reference.Name + " needs a Hash of sha256- and 64 lowercase hexadecimal digits");
            return null;
        }

        string shipped = Path.Combine(LibraryLocator.ShippedSources(environment), hash);
        if (Directory.Exists(shipped))
        {
            return shipped;
        }

        string cache = BuildPaths.FetchedSources(environment);
        string content = Path.Combine(cache, hash);
        if (Directory.Exists(content))
        {
            return content;
        }

        string? fetched = Store(runner, reference.Url!, cache, hash, out string actual, out string? failure);
        if (failure is not null)
        {
            Report(diagnostics, DiagnosticCode.CD0001, referrer, "the SourceReference " + reference.Name + " could not be fetched: " + failure);
        }
        else if (fetched is null)
        {
            Report(diagnostics, DiagnosticCode.CD0010, referrer, reference.Name + " has the hash " + actual);
        }

        return fetched;
    }

    public static string? Add(IProcessRunner runner, string url, Func<string, string?> environment, out string hash, out string? failure) =>
        Store(runner, url, BuildPaths.FetchedSources(environment), null, out hash, out failure);

    private static string? Store(IProcessRunner runner, string url, string cache, string? expected, out string actual, out string? failure)
    {
        actual = string.Empty;
        string work = Path.Combine(cache, Path.GetRandomFileName());
        string unpacked = Path.Combine(work, "content");
        Directory.CreateDirectory(unpacked);
        try
        {
            bool commit = url.StartsWith(GitPrefix, StringComparison.Ordinal);
            var executables = new HashSet<string>(StringComparer.Ordinal);
            failure = commit ? Checkout(runner, url[GitPrefix.Length..], unpacked, executables) : Unpack(runner, url, work, unpacked, executables);
            if (failure is not null)
            {
                return null;
            }

            string root = commit ? unpacked : ContentRoot(unpacked);
            actual = ContentHash.Of(root, Under(executables, Path.GetRelativePath(unpacked, root)));
            if (expected is not null && actual != expected)
            {
                return null;
            }

            string content = Path.Combine(cache, actual);
            try
            {
                Directory.Move(root, content);
            }
            catch (IOException) when (Directory.Exists(content))
            {
            }

            return content;
        }
        finally
        {
            Discard(work);
        }
    }

    public static string NameOf(string url)
    {
        string address = url.Split(CommitSeparator)[0].TrimEnd('/');
        string file = address[(address.LastIndexOf('/') + 1)..];
        string? extension = _tarExtensions.Append(ZipExtension).Append(GitMetadata).FirstOrDefault(known => file.EndsWith(known, StringComparison.Ordinal));
        return extension is null ? file : file[..^extension.Length];
    }

    private static string ContentRoot(string unpacked)
    {
        string[] entries = Directory.GetFileSystemEntries(unpacked);
        return entries is [var only] && new DirectoryInfo(only) is { Exists: true, LinkTarget: null } ? only : unpacked;
    }

    private static HashSet<string> Under(HashSet<string> paths, string directory)
    {
        if (directory == CurrentDirectory)
        {
            return paths;
        }

        string prefix = directory + "/";
        return paths.Where(path => path.StartsWith(prefix, StringComparison.Ordinal)).Select(path => path[prefix.Length..]).ToHashSet(StringComparer.Ordinal);
    }

    private static string? Unpack(IProcessRunner runner, string url, string work, string unpacked, HashSet<string> executables)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? address))
        {
            return url + " is not a URL";
        }

        string? extension = url.EndsWith(ZipExtension, StringComparison.Ordinal)
            ? ZipExtension
            : _tarExtensions.FirstOrDefault(known => url.EndsWith(known, StringComparison.Ordinal));
        if (extension is null)
        {
            return url + " is not a .tar.gz, .tar.xz or .zip archive";
        }

        string archive = Path.Combine(work, "archive" + extension);
        try
        {
            if (address.IsFile)
            {
                File.Copy(address.LocalPath, archive);
            }
            else
            {
                Download(address, archive);
            }

            if (extension == ZipExtension)
            {
                ZipFile.ExtractToDirectory(archive, unpacked);
                using ZipArchive zip = ZipFile.OpenRead(archive);
                executables.UnionWith(zip.Entries
                    .Where(entry => ((entry.ExternalAttributes >> ZipModeShift) & (int)Execute) != 0)
                    .Select(entry => entry.FullName));
                return null;
            }
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException or InvalidDataException or UnauthorizedAccessException)
        {
            return exception.Message;
        }

        ToolResult extracted = runner.Run("tar", ["-xf", archive, "-C", unpacked]);
        if (extracted.ExitCode != 0)
        {
            return extracted.StandardError.Trim();
        }

        ToolResult listed = runner.Run("tar", ["-tvf", archive], _listingLocale);
        if (listed.ExitCode != 0)
        {
            return listed.StandardError.Trim();
        }

        foreach (string line in listed.StandardOutput.Split('\n'))
        {
            if (ExecutableEntry(line.TrimEnd('\r'), unpacked) is { } path)
            {
                executables.Add(path);
            }
        }

        return null;
    }

    private static string? ExecutableEntry(string line, string unpacked)
    {
        if (line.Length <= ModeLength || line[0] is not (RegularEntry or HardLinkEntry) || !line.AsSpan(1, ModeLength - 1).ContainsAny(_executeMarks))
        {
            return null;
        }

        int link = line[0] == HardLinkEntry ? line.LastIndexOf(HardLinkMark, StringComparison.Ordinal) : -1;
        string entry = link < 0 ? line : line[..link];
        for (int space = entry.IndexOf(' '); space >= 0; space = entry.IndexOf(' ', space + 1))
        {
            string name = entry[(space + 1)..];
            string path = name.StartsWith(CurrentPrefix, StringComparison.Ordinal) ? name[CurrentPrefix.Length..] : name;
            if (path.Length > 0 && !Path.IsPathRooted(path) && File.Exists(Path.Combine(unpacked, path)))
            {
                return path;
            }
        }

        return null;
    }

    private static void Download(Uri address, string target)
    {
        using var client = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        using HttpResponseMessage response = client.Send(request, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        using Stream body = response.Content.ReadAsStream();
        using FileStream file = File.Create(target);
        body.CopyTo(file);
    }

    private static string? Checkout(IProcessRunner runner, string url, string unpacked, HashSet<string> executables)
    {
        int separator = url.LastIndexOf(CommitSeparator);
        if (separator < 0)
        {
            return url + " names no commit";
        }

        string repository = url[..separator];
        string commit = url[(separator + 1)..];
        ToolResult result = Git(runner, unpacked, "init", "--quiet");
        if (result.ExitCode != 0)
        {
            return result.StandardError.Trim();
        }

        string revision = "FETCH_HEAD";
        result = Git(runner, unpacked, "fetch", "--quiet", "--no-recurse-submodules", repository, commit);
        if (result.ExitCode != 0)
        {
            string refusal = result.StandardError.Trim();
            revision = commit;
            if (Git(runner, unpacked, "fetch", "--quiet", "--no-recurse-submodules", repository, BranchRefs, TagRefs).ExitCode != 0
                || Git(runner, unpacked, "cat-file", "-e", commit + "^{commit}").ExitCode != 0)
            {
                return refusal;
            }
        }

        result = Git(runner, unpacked, "-c", "core.autocrlf=false", "-c", "core.eol=lf", "checkout", "--quiet", "--detach", revision);
        if (result.ExitCode != 0)
        {
            return result.StandardError.Trim();
        }

        result = Git(runner, unpacked, "ls-files", "--stage", "-z");
        if (result.ExitCode != 0)
        {
            return result.StandardError.Trim();
        }

        executables.UnionWith(result.StandardOutput.Split('\0')
            .Where(entry => entry.StartsWith(ExecutableMode, StringComparison.Ordinal))
            .Select(entry => entry[(entry.IndexOf('\t') + 1)..]));
        Discard(Path.Combine(unpacked, GitMetadata));
        return null;
    }

    private static ToolResult Git(IProcessRunner runner, string directory, params string[] arguments) =>
        runner.Run("git", ["-C", directory, .. arguments]);

    private static void Discard(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        var files = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        foreach (string file in Directory.EnumerateFiles(directory, "*", files))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(directory, true);
    }

    private static void Report(DiagnosticBag diagnostics, DiagnosticCode code, string referrer, string note) =>
        diagnostics.Add(code, new Location(referrer, 0, 0), new Note(null, note));

    [GeneratedRegex("^sha256-[0-9a-f]{64}$")]
    private static partial Regex HashSpelling();
}
