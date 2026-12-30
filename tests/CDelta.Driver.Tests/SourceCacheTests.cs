using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Driver.Tests;

public sealed class SourceCacheTests
{
    private static readonly Dictionary<string, string> _tipsOnly = new()
    {
        ["GIT_CONFIG_COUNT"] = "1",
        ["GIT_CONFIG_KEY_0"] = "protocol.version",
        ["GIT_CONFIG_VALUE_0"] = "0",
    };

    private const string Script = "exit 0\n";
    private const string Plain = "text\n";
    private const string Top = "tool-1.0/";
    private const UnixFileMode Readable = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead;
    private const UnixFileMode Runnable = Readable | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;
    private const int ZipModeShift = 16;

    [Theory]
    [InlineData(".tar.gz")]
    [InlineData(".tar.xz")]
    [InlineData(".zip")]
    public void TheExecuteModeOfAnArchiveEntryIsHashedWhereTheFilesystemLosesIt(string extension)
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-archive").FullName;
        string archive = Path.Combine(directory, "tool" + extension);
        (string Path, string Text, UnixFileMode Mode)[] files = [("run me.sh", Script, Runnable), ("notes.txt", Plain, Readable)];
        if (extension == ".zip")
        {
            Zip(archive, files);
        }
        else
        {
            Tar(directory, archive, files);
        }

        string content = Add(new ModelessRunner(), new Uri(archive).AbsoluteUri);

        Assert.Equal(Hash(("f", Plain, "notes.txt"), ("x", Script, "run me.sh")), Path.GetFileName(content));
    }

    [Fact]
    public void TheExecuteModeOfACommitIsHashedWhereTheFilesystemLosesIt()
    {
        string repository = Directory.CreateTempSubdirectory("cdelta-repository").FullName;
        Git(repository, "init", "--quiet");
        File.WriteAllText(Path.Combine(repository, "notes.txt"), Plain);
        File.WriteAllText(Path.Combine(repository, "run me.sh"), Script);
        Git(repository, "add", "--all");
        Git(repository, "update-index", "--chmod=+x", "run me.sh");
        Git(repository, "-c", "user.name=test", "-c", "user.email=test@localhost", "commit", "--quiet", "--message", "content");
        string commit = Git(repository, "rev-parse", "HEAD").Trim();

        string content = Add(new ModelessRunner(), "git+" + new Uri(repository).AbsoluteUri + "#" + commit);

        Assert.Equal(Hash(("f", Plain, "notes.txt"), ("x", Script, "run me.sh")), Path.GetFileName(content));
    }

    [Fact]
    public void TheCacheShippedWithTheLibraryIsReadWithoutFetching()
    {
        string library = Directory.CreateTempSubdirectory("cdelta-lib").FullName;
        string hash = "sha256-" + new string('a', 64);
        string shipped = Directory.CreateDirectory(Path.Combine(library, "sources", hash)).FullName;
        string cache = Directory.CreateTempSubdirectory("cdelta-cache").FullName;
        var reference = new SourceReference("shapes", "file:///nowhere/shapes.tar.gz", null, null, null, null, null, null, hash);
        var diagnostics = new DiagnosticBag();

        string? content = SourceCache.Fetch(
            new ProcessRunner(),
            reference,
            "project",
            name => name == "CDELTA_LIB" ? library : name == BuildPaths.CacheVariable ? cache : null,
            diagnostics);

        Assert.Equal(shipped, content);
        Assert.False(diagnostics.HasError);
    }

    [Fact]
    public void ACommitTheServerDoesNotServeByNameComesThroughTheRefs()
    {
        string repository = Directory.CreateTempSubdirectory("cdelta-repository").FullName;
        Git(repository, "init", "--quiet");
        File.WriteAllText(Path.Combine(repository, "value.c"), "int first;\n");
        Commit(repository);
        string first = Git(repository, "rev-parse", "HEAD").Trim();
        File.WriteAllText(Path.Combine(repository, "value.c"), "int second;\n");
        Commit(repository);

        string content = Add(new EnvironmentRunner(_tipsOnly), "git+" + new Uri(repository).AbsoluteUri + "#" + first);

        Assert.Equal("int first;\n", File.ReadAllText(Path.Combine(content, "value.c")));
    }

    private static string Add(IProcessRunner runner, string url)
    {
        string cache = Directory.CreateTempSubdirectory("cdelta-cache").FullName;
        string? content = SourceCache.Add(runner, url, name => name == BuildPaths.CacheVariable ? cache : null, out _, out string? failure);
        Assert.True(content is not null, failure);
        return content;
    }

    private static string Hash(params (string Kind, string Text, string Path)[] files) =>
        "sha256-" + Digest(string.Concat(files.Select(file => file.Kind + " " + Digest(file.Text) + " " + file.Path + "\n")));

    private static string Digest(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static void Zip(string archive, (string Path, string Text, UnixFileMode Mode)[] files)
    {
        using ZipArchive zip = ZipFile.Open(archive, ZipArchiveMode.Create);
        foreach ((string path, string text, UnixFileMode mode) in files)
        {
            ZipArchiveEntry entry = zip.CreateEntry(Top + path);
            entry.ExternalAttributes = (int)mode << ZipModeShift;
            using Stream stream = entry.Open();
            stream.Write(Encoding.UTF8.GetBytes(text));
        }
    }

    private static void Tar(string directory, string archive, (string Path, string Text, UnixFileMode Mode)[] files)
    {
        string plain = Path.Combine(directory, "plain.tar");
        using (var writer = new TarWriter(File.Create(plain), TarEntryFormat.Pax))
        {
            foreach ((string path, string text, UnixFileMode mode) in files)
            {
                writer.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, Top + path) { Mode = mode, DataStream = new MemoryStream(Encoding.UTF8.GetBytes(text)) });
            }
        }

        bool gzip = archive.EndsWith(".gz", StringComparison.Ordinal);
        ToolResult compressed = new ProcessRunner().Run(gzip ? "gzip" : "xz", [plain]);
        Assert.True(compressed.ExitCode == 0, compressed.StandardError);
        File.Move(plain + (gzip ? ".gz" : ".xz"), archive);
    }

    private static void Commit(string repository)
    {
        Git(repository, "add", "--all");
        Git(repository, "-c", "user.name=test", "-c", "user.email=test@localhost", "commit", "--quiet", "--message", "content");
    }

    private static string Git(string repository, params string[] arguments)
    {
        ToolResult result = new ProcessRunner().Run("git", ["-C", repository, .. arguments]);
        Assert.True(result.ExitCode == 0, result.StandardError);
        return result.StandardOutput;
    }

    private sealed class ModelessRunner : IProcessRunner
    {
        public ToolResult Run(string executable, IReadOnlyList<string> arguments) => Run(executable, arguments, new Dictionary<string, string>());

        public ToolResult Run(string executable, IReadOnlyList<string> arguments, IReadOnlyDictionary<string, string> environment)
        {
            ToolResult result = new ProcessRunner().Run(executable, arguments, environment);
            int into = arguments.ToList().IndexOf("-C");
            if (!OperatingSystem.IsWindows() && into >= 0 && (arguments.Contains("-xf") || arguments.Contains("checkout")))
            {
                foreach (string file in Directory.EnumerateFiles(arguments[into + 1], "*", SearchOption.AllDirectories))
                {
                    File.SetUnixFileMode(file, File.GetUnixFileMode(file) & ~(UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute));
                }
            }

            return result;
        }
    }

    private sealed class EnvironmentRunner(IReadOnlyDictionary<string, string> environment) : IProcessRunner
    {
        public ToolResult Run(string executable, IReadOnlyList<string> arguments) => new ProcessRunner().Run(executable, arguments, environment);
    }
}
