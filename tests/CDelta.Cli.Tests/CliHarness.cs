using CDelta.Tests;
using CDelta.Toolchain;

namespace CDelta.Cli.Tests;

internal sealed record CliResult(int Status, string Output, string Error);

internal static class Cli
{
    public static CliResult Run(params string[] args) => Run(new RecordingHost(), args);

    public static CliResult Run(IDotnetHost host, params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        TextWriter previousOutput = Console.Out;
        TextWriter previousError = Console.Error;
        string mode = DiagnosticStream.Mode;
        Console.SetOut(output);
        Console.SetError(error);
        DiagnosticStream.Mode = "never";
        try
        {
            return new CliResult(Program.Dispatch(args, new ProcessRunner(), host), output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(previousOutput);
            Console.SetError(previousError);
            DiagnosticStream.Mode = mode;
        }
    }

    public static CliResult RunIn(string directory, params string[] args)
    {
        string previous = Directory.GetCurrentDirectory();
        Directory.SetCurrentDirectory(directory);
        try
        {
            return Run(args);
        }
        finally
        {
            Directory.SetCurrentDirectory(previous);
        }
    }
}

internal sealed class RecordingHost : IDotnetHost
{
    public const int ExitCode = 7;

    public List<IReadOnlyList<string>> Invocations { get; } = [];

    public int Run(IReadOnlyList<string> arguments)
    {
        Invocations.Add(arguments);
        return ExitCode;
    }
}

internal sealed class Workspace : IDisposable
{
    private const string RelativeSdk = "../../../../sdk";
    private const string ShallowRelativeSdk = "../../../sdk";

    public Workspace() => Root = Directory.CreateTempSubdirectory("cdc-cli").FullName;

    public string Root { get; }

    public static string Sdk => Path.Combine(GoldenFile.RepositoryRoot(), "sdk");

    public string Join(params string[] parts) => Path.Combine([Root, .. parts]);

    public string Write(string name, string text)
    {
        string path = Join(name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    public string Project(string name, string properties = "", string items = "") => Write(
        name,
        "<Project>\n\n  <Import Project=\"" + Sdk + "/CDelta.Sdk/Sdk/Sdk.props\" />\n\n  <PropertyGroup>\n    " + properties + "\n  </PropertyGroup>\n\n"
        + (items.Length == 0 ? string.Empty : "  <ItemGroup>\n    " + items + "\n  </ItemGroup>\n\n")
        + "  <Import Project=\"" + Sdk + "/CDelta.Sdk/Sdk/Sdk.targets\" />\n\n</Project>\n");

    public string CopyCase(string name)
    {
        string source = Path.Combine(GoldenFile.RepositoryRoot(), "tests", "e2e", name);
        string target = Join(name);
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, file);
            string[] parts = relative.Split(Path.DirectorySeparatorChar);
            if (parts.Contains("obj") || parts.Contains("bin"))
            {
                continue;
            }

            string copy = Path.Combine(target, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            if (Path.GetExtension(file) == ".csproj")
            {
                File.WriteAllText(copy, File.ReadAllText(file).Replace(RelativeSdk, Sdk, StringComparison.Ordinal).Replace(ShallowRelativeSdk, Sdk, StringComparison.Ordinal));
            }
            else
            {
                File.Copy(file, copy);
            }
        }

        return target;
    }

    public void Dispose() => Directory.Delete(Root, true);
}
