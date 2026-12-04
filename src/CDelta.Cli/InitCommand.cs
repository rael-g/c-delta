using CDelta.Diagnostics;
using CDelta.Driver;

namespace CDelta.Cli;

internal static class InitCommand
{
    private const int Success = 0;
    private const int Failure = 1;
    private const int VersionParts = 3;
    private const string ExecutableType = "Exe";
    private const string LibraryType = "Library";
    private const string IgnoreFile = ".gitignore";
    private const string IgnoredDirectories = "bin/\nobj/\n";
    private const string EntryFile = "Program.cs";
    private const string LibraryFile = "Library.cs";
    private const string Entry = "static class Program\n{\n    static void Main()\n    {\n    }\n}\n";

    public static int Run(string directory, bool library)
    {
        string name = new DirectoryInfo(directory).Name;
        string version = typeof(InitCommand).Assembly.GetName().Version!.ToString(VersionParts);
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

        return Success;
    }

    private static int Report(DiagnosticBag diagnostics)
    {
        foreach (CDelta.Diagnostics.Diagnostic item in diagnostics.Items)
        {
            Console.Error.WriteLine(DiagnosticFormatter.Format(item));
        }

        return Failure;
    }
}
