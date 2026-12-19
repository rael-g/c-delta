using CDelta.Tests;
using CDelta.Toolchain;

namespace CDelta.Driver.Tests;

public sealed class ProjectItemsTests
{
    private const string ItemsHeading = "### Items";

    private static readonly (string Item, string[] Metadata)[] _documented =
    [
        ("Compile", []),
        ("CSource", ["Flags"]),
        ("AsmSource", ["Flags"]),
        ("CppSource", ["Flags"]),
        ("CIncludeDir", []),
        ("CHeader", []),
        ("CAnnotations", []),
        ("CProjection", []),
        ("CDefine", ["Value"]),
        ("NativeLibrary", ["Linkage", "PkgConfig", "Host"]),
        ("PrebuiltLibrary", ["Url", "Hash", "Targets", "Linkage", "Optional"]),
        ("SourceReference", ["Url", "Hash", "Path", "Linkage", "Sources", "IncludeDirs", "Defines", "Recipe", "PkgConfig", "Host"]),
        ("PackageReference", ["Linkage", "Host"]),
        ("ProjectReference", ["Linkage", "Host"]),
        ("NativeLibraryDir", []),
        ("PkgConfigPath", []),
        ("CConfigHeader", ["Style", "Header", "Values"]),
        ("BuildOption", ["Value", "Type"]),
        ("Content", ["CopyToOutputDirectory", "Link"]),
        ("None", ["CopyToOutputDirectory", "Link"]),
    ];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void MSBuildAcceptsEveryDocumentedItemWithItsMetadata(bool asAttributes)
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-items").FullName;
        try
        {
            string project = Path.Combine(directory, "items.csproj");
            string items = string.Concat(_documented.Select(item => Element(item.Item, item.Metadata, asAttributes)));
            File.WriteAllText(project, "<Project><ItemGroup>" + items + "</ItemGroup></Project>");

            ToolResult result = new ProcessRunner().Run("dotnet", ["msbuild", project, "-getItem:" + string.Join(',', _documented.Select(item => item.Item))]);

            Assert.True(result.ExitCode == 0, result.StandardOutput + result.StandardError);
            Assert.All(_documented.SelectMany(item => item.Metadata), name => Assert.Contains("\"" + name + "\": \"x\"", result.StandardOutput, StringComparison.Ordinal));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void TheItemsTableNamesEveryMetadataOfEveryItem()
    {
        string[] rows =
        [
            .. File.ReadAllLines(Path.Combine(GoldenFile.RepositoryRoot(), "docs", "language", "modules-build.md"))
                .SkipWhile(line => line != ItemsHeading)
                .Skip(1)
                .TakeWhile(line => !line.StartsWith("###", StringComparison.Ordinal))
                .Where(line => line.StartsWith("| `", StringComparison.Ordinal)),
        ];

        Assert.All(_documented, item =>
        {
            string row = Assert.Single(rows, line => line.Split('|')[1].Contains("`" + item.Item + "`", StringComparison.Ordinal));
            Assert.All(item.Metadata, name => Assert.Contains("`" + name + "`", row.Split('|')[2], StringComparison.Ordinal));
        });
    }

    private static string Element(string item, string[] metadata, bool asAttributes) =>
        asAttributes
            ? "<" + item + " Include=\"a\"" + string.Concat(metadata.Select(name => " " + name + "=\"x\"")) + " />"
            : "<" + item + " Include=\"a\">" + string.Concat(metadata.Select(name => "<" + name + ">x</" + name + ">")) + "</" + item + ">";
}
