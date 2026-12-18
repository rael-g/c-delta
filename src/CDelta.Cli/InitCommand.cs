using System.Reflection;
using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Frontend.CSharp;

namespace CDelta.Cli;

internal static class InitCommand
{
    private const int Success = 0;
    private const int Failure = 1;
    private const char BuildMetadataSeparator = '+';
    private const string ExecutableType = "Exe";
    private const string LibraryType = "Library";
    private const string IgnoreFile = ".gitignore";
    private const string IgnoredDirectories = "bin/\nobj/\n";
    private const string EntryFile = "Program" + SourceFiles.Extension;
    private const string LibraryFile = "Library" + SourceFiles.Extension;
    private const string EditorDirectory = ".vscode";
    private const string LaunchFile = "launch.json";
    private const string LaunchTemplate = "{\n  \"version\": \"0.2.0\",\n  \"configurations\": [\n    {\n      \"type\": \"cdelta\",\n      \"request\": \"launch\",\n      \"name\": \"CΔ: debug\",\n      \"program\": \"${workspaceFolder}/{0}.csproj\"\n    }\n  ]\n}\n";
    private const string Entry = "static class Program\n{\n    static void Main()\n    {\n    }\n}\n";

    internal static string ToolVersion()
    {
        string version = typeof(InitCommand).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        int metadata = version.IndexOf(BuildMetadataSeparator, StringComparison.Ordinal);
        return metadata < 0 ? version : version[..metadata];
    }

    public static int Run(string directory, bool library)
    {
        string name = new DirectoryInfo(directory).Name;
        string version = ToolVersion();
        string project = "<Project Sdk=\"CDelta.Sdk/" + version + "\">\n\n  <PropertyGroup>\n    <OutputType>"
            + (library ? LibraryType : ExecutableType) + "</OutputType>\n  </PropertyGroup>\n\n</Project>\n";
        var diagnostics = new DiagnosticBag();
        string? packageName = PackageNames.Derive(name);
        if (library && packageName is null)
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location(name, 0, 0), new Note(null, "no package name can be derived from the directory name"));
            return Report(diagnostics);
        }

        (string File, string Text)[] files =
        [
            (name + ".csproj", project),
            library ? (LibraryFile, "public static class " + PackageNames.TypeName(packageName!) + "\n{\n}\n") : (EntryFile, Entry),
            (IgnoreFile, IgnoredDirectories),
        ];
        foreach ((string file, _) in files)
        {
            if (Path.Exists(Path.Combine(directory, file)))
            {
                diagnostics.Add(DiagnosticCode.CD0001, new Location(file, 0, 0), new Note(null, "the file already exists"));
            }
        }

        if (diagnostics.HasError)
        {
            return Report(diagnostics);
        }

        foreach ((string file, string text) in files)
        {
            File.WriteAllText(Path.Combine(directory, file), text);
        }

        string launch = Path.Combine(directory, EditorDirectory, LaunchFile);
        if (!File.Exists(launch))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(launch)!);
            File.WriteAllText(launch, LaunchTemplate.Replace("{0}", name, StringComparison.Ordinal));
        }

        return Success;
    }

    private static int Report(DiagnosticBag diagnostics)
    {
        DiagnosticStream.Write(diagnostics.Items.Select(DiagnosticFormatter.Format));

        return Failure;
    }
}
