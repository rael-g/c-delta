using CDelta.Diagnostics;
using CDelta.Frontend.CSharp;

namespace CDelta.Cli;

internal static class TestTemplate
{
    private const int Success = 0;
    private const int Failure = 1;
    private const string ProjectExtension = ".csproj";
    private const string ProjectPattern = "*" + ProjectExtension;
    private const string TestsFile = "Tests" + SourceFiles.Extension;
    private const string Tests = "static class Tests\n{\n    [Test]\n    static void Passes()\n    {\n    }\n}\n";

    public static int Run(string target, string? name, string? reference, string directory)
    {
        var diagnostics = new DiagnosticBag();
        string projectFile = (name ?? new DirectoryInfo(target).Name) + ProjectExtension;
        if (Directory.Exists(target) && Directory.GetFiles(target, ProjectPattern).Length > 0)
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location(target, 0, 0), new Note(null, "the directory already holds a project file"));
        }

        if (File.Exists(Path.Combine(target, TestsFile)))
        {
            diagnostics.Add(DiagnosticCode.CD0001, new Location(TestsFile, 0, 0), new Note(null, "the file already exists"));
        }

        string? referenced = reference is null ? null : Referenced(Path.GetFullPath(reference, directory), diagnostics);
        if (diagnostics.HasError)
        {
            DiagnosticStream.Write(diagnostics.Items.Select(DiagnosticFormatter.Format));
            return Failure;
        }

        Directory.CreateDirectory(target);
        string include = referenced is null
            ? string.Empty
            : "  <ItemGroup>\n    <ProjectReference Include=\"" + Path.GetRelativePath(target, referenced).Replace('\\', '/') + "\" />\n  </ItemGroup>\n\n";
        File.WriteAllText(
            Path.Combine(target, projectFile),
            "<Project Sdk=\"CDelta.Sdk/" + InitCommand.ToolVersion() + "\">\n\n  <PropertyGroup>\n    <IsTestProject>true</IsTestProject>\n  </PropertyGroup>\n\n" + include + "</Project>\n");
        File.WriteAllText(Path.Combine(target, TestsFile), Tests);
        return Success;
    }

    private static string? Referenced(string path, DiagnosticBag diagnostics)
    {
        if (File.Exists(path))
        {
            return path;
        }

        if (Directory.Exists(path) && Directory.GetFiles(path, ProjectPattern) is [var only])
        {
            return only;
        }

        diagnostics.Add(DiagnosticCode.CD0001, new Location(path, 0, 0), new Note(null, "the project to test does not exist"));
        return null;
    }
}
