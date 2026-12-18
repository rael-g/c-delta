namespace CDelta.Frontend.CSharp.Tests;

public sealed class EditorConfigsTests : IDisposable
{
    private const string IndentSize = "indent_size";

    private readonly string _directory = Directory.CreateTempSubdirectory("cdelta-editorconfig").FullName;

    public void Dispose() => Directory.Delete(_directory, true);

    private string Setup(string config)
    {
        File.WriteAllText(Path.Combine(_directory, ".editorconfig"), "root = true\n" + config);
        return _directory;
    }

    private string? Option(string name, string key) => EditorConfigs.Effective(Path.Combine(_directory, name)).GetValueOrDefault(key);

    [Fact]
    public void ACszFileTakesTheSectionsOfCs()
    {
        Setup("[*.cs]\nindent_size = 2\n");

        Assert.Equal("2", Option("A.csz", IndentSize));
    }

    [Fact]
    public void ARelativePathFindsTheSameOptions()
    {
        Setup("[*.cs]\nindent_size = 2\n");
        string relative = Path.GetRelativePath(Environment.CurrentDirectory, Path.Combine(_directory, "A.csz"));

        Assert.Equal("2", EditorConfigs.Effective(relative).GetValueOrDefault(IndentSize));
    }

    [Fact]
    public void ACszSectionOverridesTheCsSection()
    {
        Setup("[*.cs]\nindent_size = 2\n[*.csz]\nindent_size = 3\n");

        Assert.Equal("3", Option("A.csz", IndentSize));
    }

    [Fact]
    public void AGroupedSectionOfCsAppliesToCsz()
    {
        Setup("[*.{cs,vb}]\nindent_size = 5\n");

        Assert.Equal("5", Option("A.csz", IndentSize));
    }

    [Fact]
    public void ACsFileIgnoresTheCszSection()
    {
        Setup("[*.cs]\nindent_size = 2\n[*.csz]\nindent_size = 3\n");

        Assert.Equal("2", Option("A.cs", IndentSize));
    }

    [Fact]
    public void ACszOnlySectionLeavesCsWithoutTheOption()
    {
        Setup("[*.csz]\nindent_size = 3\n");

        Assert.Null(Option("A.cs", IndentSize));
    }
}
