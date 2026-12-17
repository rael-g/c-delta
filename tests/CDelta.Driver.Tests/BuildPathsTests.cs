namespace CDelta.Driver.Tests;

public sealed class BuildPathsTests
{
    private static readonly string _root = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "cdelta-paths"));
    private static readonly string _project = Path.Combine(_root, "tree", "app", "app.csproj");

    [Fact]
    public void TheProjectCacheDirectoryWinsOverTheVariableAndTheDefault()
    {
        string project = Path.Combine(_root, "project");
        string variable = Path.Combine(_root, "variable");
        Func<string, string?> environment = name => name switch
        {
            BuildPaths.CacheVariable => variable,
            "XDG_CACHE_HOME" => Path.Combine(_root, "xdg"),
            _ => null,
        };

        Assert.Equal(project, BuildPaths.CacheRoot(BuildPaths.WithCache(environment, project)));
        Assert.Equal(variable, BuildPaths.CacheRoot(BuildPaths.WithCache(environment, null)));
        Assert.StartsWith(variable, BuildPaths.ComptimeResults(environment), StringComparison.Ordinal);
    }

    [Fact]
    public void TheVariableWinsOverTheDefault()
    {
        string xdg = Path.Combine(_root, "xdg");
        Func<string, string?> environment = name => name == "XDG_CACHE_HOME" ? xdg : null;

        Assert.Equal(Path.Combine(xdg, "cdelta"), BuildPaths.CacheRoot(environment));
        Assert.Equal(Path.Combine(_root, "variable"), BuildPaths.CacheRoot(name => name == BuildPaths.CacheVariable ? Path.Combine(_root, "variable") : environment(name)));
    }

    [Fact]
    public void ArtifactsPathGathersTheOutputAndTheIntermediateFilesOfAProject()
    {
        string artifacts = Path.Combine(_root, "tree", "build");
        ProjectPlan plan = Plan() with { ArtifactsPath = artifacts };

        Assert.Equal(Path.Combine(artifacts, "obj", "app", "cdelta"), BuildPaths.ProjectIntermediate(plan));
        Assert.Equal(Path.Combine(artifacts, "bin", "app", "release_x86_64-linux-gnu"), BuildPaths.ProjectOutputDirectory(plan, "Release", "x86_64-linux-gnu"));
    }

    [Fact]
    public void WithoutArtifactsTheOutputAndTheIntermediateFilesStayUnderTheProject()
    {
        ProjectPlan plan = Plan();

        Assert.Equal(Path.Combine(_root, "tree", "app", "obj", "cdelta"), BuildPaths.ProjectIntermediate(plan));
        Assert.Equal(Path.Combine(_root, "tree", "app", "bin", "Debug", "x86_64-linux-gnu"), BuildPaths.ProjectOutputDirectory(plan, "Debug", "x86_64-linux-gnu"));
    }

    private static ProjectPlan Plan() =>
        new(_project, "app", null, null, null, false, [], [], [], [], [], [], [], [], null, null, []);
}
