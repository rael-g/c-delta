using CDelta.Diagnostics;

namespace CDelta.Driver.Tests;

public sealed class SolutionFileTests
{
    [Fact]
    public void ASlnxListsItsProjectsInFoldersToo()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-sln").FullName;
        try
        {
            string path = Path.Combine(directory, "all.slnx");
            File.WriteAllText(path, "<Solution><Folder Name=\"/a/\"><Project Path=\"one/one.csproj\" /></Folder><Project Path=\"two\\two.csproj\" /><Project Path=\"x.vcxproj\" /></Solution>");

            IReadOnlyList<string>? projects = SolutionFile.Projects(path, new DiagnosticBag());

            Assert.Equal([Path.Combine(directory, "one", "one.csproj"), Path.Combine(directory, "two", "two.csproj")], projects);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void ASlnListsItsProjectsAndSkipsFolders()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-sln").FullName;
        try
        {
            string path = Path.Combine(directory, "all.sln");
            File.WriteAllText(
                path,
                "Microsoft Visual Studio Solution File, Format Version 12.00\n"
                + "Project(\"{9A19103F-16F7-4668-BE54-9A1E7A4F7556}\") = \"one\", \"one\\one.csproj\", \"{11111111-1111-1111-1111-111111111111}\"\nEndProject\n"
                + "Project(\"{2150E333-8FDC-42A3-9474-1A3956D46DE8}\") = \"dir\", \"dir\", \"{22222222-2222-2222-2222-222222222222}\"\nEndProject\n");

            IReadOnlyList<string>? projects = SolutionFile.Projects(path, new DiagnosticBag());

            Assert.Equal([Path.Combine(directory, "one", "one.csproj")], projects);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void AMissingSolutionIsAnError()
    {
        var diagnostics = new DiagnosticBag();

        Assert.Null(SolutionFile.Projects("/nowhere/none.slnx", diagnostics));
        Assert.Equal(DiagnosticCode.CD0001, Assert.Single(diagnostics.Items).Code);
    }
}
