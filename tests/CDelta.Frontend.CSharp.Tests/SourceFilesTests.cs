namespace CDelta.Frontend.CSharp.Tests;

public sealed class SourceFilesTests
{
    [Theory]
    [InlineData("a/Program.csz", true)]
    [InlineData("a/Program.cs", true)]
    [InlineData("a/Program.CSZ", true)]
    [InlineData("a/app.csproj", false)]
    [InlineData("a/notes.txt", false)]
    [InlineData("a/Program.cszx", false)]
    public void RecognizesTheExtensionsOfASource(string path, bool expected) =>
        Assert.Equal(expected, SourceFiles.IsSource(path));

    [Fact]
    public void EnumeratesBothExtensionsBelowADirectory()
    {
        string root = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(Path.Combine(root, "nested"));
        try
        {
            foreach (string name in new[] { "a.csz", "b.cs", "c.csproj", "d.txt", "nested/e.csz" })
            {
                File.WriteAllText(Path.Combine(root, name), string.Empty);
            }

            string[] found = [.. SourceFiles.Enumerate(root).Select(path => Path.GetRelativePath(root, path).Replace('\\', '/')).Order(StringComparer.Ordinal)];

            Assert.Equal(["a.csz", "b.cs", "nested/e.csz"], found);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void NamesAStubWithTheExtension() => Assert.Equal(".g.csz", SourceFiles.StubSuffix);
}
