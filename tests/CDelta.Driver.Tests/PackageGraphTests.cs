using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Driver.Tests;

public sealed class PackageGraphTests
{
    private const string Name = "shapes";

    [Fact]
    public void TheReferenceNearestTheRootDecidesTheLinkage()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-graph").FullName;
        try
        {
            Write(directory, "middle", Reference("../vendor", "Linkage=\"System\" PkgConfig=\"shapes\""));
            string root = Write(directory, "root", "<ProjectReference Include=\"../middle/middle.csproj\" />" + Reference("../vendor", string.Empty));
            var diagnostics = new DiagnosticBag();

            ProjectPlan? plan = PackageGraph.Load(new ProcessRunner(), root, diagnostics);

            Assert.NotNull(plan);
            Assert.Empty(plan.Dependencies!.Single(dependency => dependency.PackageName == Name).Libraries);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void ReferencesThatDisagreeAtOneDistanceAreAnError()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-graph").FullName;
        try
        {
            Write(directory, "first", Reference("../vendor", string.Empty));
            Write(directory, "second", Reference("../vendor", "Linkage=\"System\" PkgConfig=\"shapes\""));
            string root = Write(directory, "root", "<ProjectReference Include=\"../first/first.csproj\" /><ProjectReference Include=\"../second/second.csproj\" />");
            var diagnostics = new DiagnosticBag();

            Assert.Null(PackageGraph.Load(new ProcessRunner(), root, diagnostics));
            Assert.Equal(DiagnosticCode.CD0001, Assert.Single(diagnostics.Items).Code);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void TheReferenceNearestAnyRootDecidesForEveryRoot()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-graph").FullName;
        try
        {
            Write(directory, "middle", Reference("../vendor", "Linkage=\"System\" PkgConfig=\"shapes\""));
            string far = Write(directory, "far", "<ProjectReference Include=\"../middle/middle.csproj\" />");
            string near = Write(directory, "near", Reference("../vendor", string.Empty));
            var diagnostics = new DiagnosticBag();

            ProjectSetPlan set = PackageGraph.LoadSet(new ProcessRunner(), [far, near], diagnostics);

            Assert.Empty(diagnostics.Items);
            Assert.Empty(set.Failed);
            foreach (ProjectPlan plan in set.Plans)
            {
                Assert.Empty(plan.Dependencies!.Single(dependency => dependency.PackageName == Name).Libraries);
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void RootsThatDisagreeAtTheSameMinimumDistanceAreAnError()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-graph").FullName;
        try
        {
            string first = Write(directory, "first", Reference("../vendor", string.Empty));
            string second = Write(directory, "second", Reference("../vendor", "Linkage=\"System\" PkgConfig=\"shapes\""));
            var diagnostics = new DiagnosticBag();

            ProjectSetPlan set = PackageGraph.LoadSet(new ProcessRunner(), [first, second], diagnostics);

            Assert.Empty(set.Plans);
            Assert.Equal(2, set.Failed.Count);
            Assert.Equal(DiagnosticCode.CD0001, Assert.Single(diagnostics.Items).Code);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void ARootThatFailsAloneLeavesTheOthersResolved()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-graph").FullName;
        try
        {
            string good = Write(directory, "good", Reference("../vendor", string.Empty));
            string also = Write(directory, "also", Reference("../vendor", string.Empty));
            string broken = Write(directory, "broken", "<ProjectReference Include=\"../missing/missing.csproj\" />");
            var diagnostics = new DiagnosticBag();

            ProjectSetPlan set = PackageGraph.LoadSet(new ProcessRunner(), [good, broken, also], diagnostics);

            Assert.Equal([good, also], set.Plans.Select(plan => plan.ProjectPath));
            Assert.Equal([broken], set.Failed);
            Assert.Single(diagnostics.Items);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static string Reference(string path, string metadata) =>
        "<SourceReference Include=\"" + Name + "\" Path=\"" + path + "\" Sources=\"*.c\" " + metadata + " />";

    [Fact]
    public void TheStdProjectIsTheRootWithNoImplicitStdBesideIt()
    {
        string directory = Directory.CreateTempSubdirectory("cdelta-graph").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(directory, "corelib"));
            File.WriteAllText(Path.Combine(directory, "corelib", "CDelta.Corelib.csproj"), "<Project />");
            string root = Write(directory, "std", "<ProjectReference Include=\"../corelib/CDelta.Corelib.csproj\" />");
            File.Move(root, Path.Combine(directory, "std", "CDelta.Std.csproj"));
            var diagnostics = new DiagnosticBag();

            ProjectPlan? plan = PackageGraph.Load(new ProcessRunner(), Path.Combine(directory, "std", "CDelta.Std.csproj"), diagnostics);

            Assert.NotNull(plan);
            Assert.Equal("CDelta.Std", plan.PackageName);
            Assert.Empty(plan.Dependencies!);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void TheRequestedTargetIsTheCDeltaTargetOfEveryProjectEvaluated()
    {
        const string Target = "aarch64-linux-gnu";
        const string Targeted = "<CDefine Include=\"TARGETED\" Condition=\"'$(CDeltaTarget)' == '" + Target + "'\" />";
        string directory = Directory.CreateTempSubdirectory("cdelta-graph").FullName;
        try
        {
            Write(directory, "middle", Targeted);
            string root = Write(directory, "root", "<ProjectReference Include=\"../middle/middle.csproj\" />" + Targeted);
            var diagnostics = new DiagnosticBag();

            ProjectPlan? plan = PackageGraph.Load(new ProcessRunner(), root, diagnostics, Target);

            Assert.NotNull(plan);
            Assert.Contains("TARGETED", plan.Defines);
            Assert.Contains("TARGETED", plan.Dependencies!.Single().Defines);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static string Write(string directory, string name, string items)
    {
        Directory.CreateDirectory(Path.Combine(directory, "vendor"));
        string project = Path.Combine(directory, name, name + ".csproj");
        Directory.CreateDirectory(Path.GetDirectoryName(project)!);
        File.WriteAllText(project, "<Project><ItemGroup>" + items + "</ItemGroup></Project>");
        return project;
    }
}
