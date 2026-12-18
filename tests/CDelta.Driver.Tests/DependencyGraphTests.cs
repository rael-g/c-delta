using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Driver.Tests;

public sealed class DependencyGraphTests
{
    private const string Feed = "feed";
    private const int HashDigits = 12;

    [Fact]
    public void EveryKindOfDependencyIsDescribedWithItsDecidingItemAndChain()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-deps").FullName;
        try
        {
            string vendor = Path.Combine(directory, "vendor");
            Directory.CreateDirectory(vendor);
            File.WriteAllText(Path.Combine(vendor, "shapes.c"), "int shapes(void) { return 1; }\n");
            WritePackage(directory, "a", "1.2.0", "<PackageReference Include=\"b\" Version=\"0.5.0\" />");
            WritePackage(directory, "b", "0.5.0", string.Empty);
            WriteAssets(directory, ("a", "1.2.0"), ("b", "0.5.0"));
            string library = Write(directory, "lib", "<NativeLibrary Include=\"m\" Linkage=\"Static\" />");
            string root = Write(
                directory,
                "root",
                "<PackageReference Include=\"a\" Version=\"1.2.0\" />",
                "<ProjectReference Include=\"../lib/lib.csproj\" />",
                "<SourceReference Include=\"shapes\" Path=\"../vendor\" Sources=\"*.c\" />",
                "<CDeltaPackage Include=\"" + CarriedProject(directory, "a", "1.2.0") + "\" />",
                "<CDeltaPackage Include=\"" + CarriedProject(directory, "b", "0.5.0") + "\" />");
            File.WriteAllText(root, File.ReadAllText(root).Replace("</Project>", "<PropertyGroup><ProjectAssetsFile>" + Path.Combine(directory, "assets.json") + "</ProjectAssetsFile></PropertyGroup></Project>", StringComparison.Ordinal));
            var diagnostics = new DiagnosticBag();

            IReadOnlyList<ResolvedDependency>? graph = PackageGraph.Describe(new ProcessRunner(), root, diagnostics);

            Assert.NotNull(graph);
            Assert.Equal(["CDelta.Std", "a", "b", "lib", "m", "shapes"], graph.Select(dependency => dependency.Name));
            AssertRow(graph, "a", "1.2.0", "package", "Static", root, 3, "root", "a");
            AssertRow(graph, "b", "0.5.0", "package", "Static", CarriedProject(directory, "a", "1.2.0"), 3, "root", "a", "b");
            AssertRow(graph, "lib", "-", "project", "Static", root, 4, "root", "lib");
            AssertRow(graph, "m", "-", "native", "Static", library, 3, "root", "lib", "m");
            string digest = ContentHash.Of(vendor)["sha256-".Length..][..HashDigits];
            AssertRow(graph, "shapes", digest, "source", "Static", root, 5, "root", "shapes");
            AssertRow(graph, "CDelta.Std", "-", "std", "Static", root, 0, "root", "CDelta.Std");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void ADependencyDecidedByTheReferenceNearestTheRootNamesThatReference()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-deps").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(directory, "vendor"));
            Write(directory, "middle", "<SourceReference Include=\"shapes\" Path=\"../vendor\" Sources=\"*.c\" Linkage=\"System\" PkgConfig=\"shapes\" />");
            string root = Write(
                directory,
                "root",
                "<ProjectReference Include=\"../middle/middle.csproj\" />",
                "<SourceReference Include=\"shapes\" Path=\"../vendor\" Sources=\"*.c\" Linkage=\"Dynamic\" />");

            IReadOnlyList<ResolvedDependency>? graph = PackageGraph.Describe(new ProcessRunner(), root, new DiagnosticBag());

            Assert.NotNull(graph);
            ResolvedDependency shapes = Assert.Single(graph, dependency => dependency.Name == "shapes");
            Assert.Equal("Dynamic", shapes.Linkage);
            Assert.Equal(new DependencyOrigin(root, 4), shapes.DecidedBy);
            Assert.Equal(["root", "shapes"], shapes.Via);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static void AssertRow(IReadOnlyList<ResolvedDependency> graph, string name, string version, string kind, string linkage, string path, int line, params string[] via)
    {
        ResolvedDependency row = Assert.Single(graph, dependency => dependency.Name == name);
        Assert.Equal(version, row.Version);
        Assert.Equal(kind, row.Kind);
        Assert.Equal(linkage, row.Linkage);
        Assert.Equal(new DependencyOrigin(path, line), row.DecidedBy);
        Assert.Equal(via, row.Via);
    }

    private static string CarriedProject(string directory, string name, string version) =>
        Path.Combine(directory, Feed, name, version, "cdelta", name + ".csproj");

    private static void WritePackage(string directory, string name, string version, string items)
    {
        string project = CarriedProject(directory, name, version);
        Directory.CreateDirectory(Path.GetDirectoryName(project)!);
        File.WriteAllText(project, "<Project>\n  <ItemGroup>\n    " + items + "\n  </ItemGroup>\n</Project>\n");
        File.WriteAllText(
            Path.Combine(directory, Feed, name, version, name + ".nuspec"),
            "<package><metadata><packageTypes><packageType name=\"CDelta\" /></packageTypes></metadata></package>");
    }

    private static void WriteAssets(string directory, params (string Name, string Version)[] packages)
    {
        string libraries = string.Join(",", packages.Select(package => "\"" + package.Name + "/" + package.Version + "\":{\"path\":\"" + package.Name + "/" + package.Version + "\",\"files\":[\"" + package.Name + ".nuspec\"]}"));
        string folder = (Path.Combine(directory, Feed) + "/").Replace("\\", "/", StringComparison.Ordinal);
        File.WriteAllText(Path.Combine(directory, "assets.json"), "{\"packageFolders\":{\"" + folder + "\":{}},\"libraries\":{" + libraries + "}}");
    }

    private static string Write(string directory, string name, params string[] items)
    {
        string project = Path.Combine(directory, name, name + ".csproj");
        Directory.CreateDirectory(Path.GetDirectoryName(project)!);
        File.WriteAllText(project, "<Project>\n  <ItemGroup>\n" + string.Concat(items.Select(item => "    " + item + "\n")) + "  </ItemGroup>\n</Project>\n");
        return project;
    }
}
