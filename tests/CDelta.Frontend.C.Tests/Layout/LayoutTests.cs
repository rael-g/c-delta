using System.Diagnostics;
using CDelta.Diagnostics;
using CDelta.Tests;
using CDelta.Toolchain;

namespace CDelta.Frontend.C.Tests.Layout;

public sealed class LayoutTests
{
    private const string FullVariable = "CDELTA_FULL";

    private sealed record HeaderSet(string[] Headers, string[] Defines, string[] Targets, bool Heavy = false);

    private static readonly string[] _allTargets = [LayoutTarget.HostTriple, LayoutTarget.AArch64Triple, LayoutTarget.WindowsTriple];
    private static readonly string[] _hostOnly = [LayoutTarget.HostTriple];

    private static readonly Dictionary<string, HeaderSet> _sets = new()
    {
        ["layout"] = new(["layout.h"], [], _allTargets),
        ["libc"] = new(["stdio.h", "stdlib.h"], [], _allTargets),
        ["zlib"] = new(["zlib.h"], [], _hostOnly),
        ["sqlite3"] = new(["sqlite3.h"], [], _hostOnly),
        ["vulkan"] = new(["vulkan/vulkan_core.h"], [], _hostOnly, true),
    };

    public static TheoryData<string, string> Cases()
    {
        var data = new TheoryData<string, string>();
        foreach ((string name, HeaderSet set) in _sets)
        {
            foreach (string target in set.Targets)
            {
                data.Add(name, target);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ImportedLayoutMatchesTheCCompiler(string setName, string triple)
    {
        HeaderSet set = _sets[setName];
        if (set.Heavy && Environment.GetEnvironmentVariable(FullVariable) != "1")
        {
            Assert.Skip("the " + setName + " header set runs at the full CI level");
            return;
        }

        var target = LayoutTarget.Find(triple);
        if (target is null)
        {
            Assert.Skip("no toolchain or runner for " + triple);
            return;
        }

        string headersDirectory = Path.Combine(GoldenFile.RepositoryRoot(), "tests", "CDelta.Frontend.C.Tests", "Headers");
        var diagnostics = new DiagnosticBag();
        var directories = ImportDirectories.Of(target.Provider, triple);
        var options = new ReadOptions(triple, directories.System, [headersDirectory], [], null, directories.Builtin);
        CImportResult import = CHeaderReader.Read(setName, [new ImportRequest(set.Headers, set.Defines, [], [])], options, diagnostics);
        Assert.False(diagnostics.HasError, string.Join("\n", diagnostics.Items.Select(i => i.Code + " " + string.Join(",", i.Notes.Select(n => n.Text)))));

        LayoutProbe probe = LayoutProbeBuilder.Build(import, set.Headers, set.Defines, triple);
        var watch = Stopwatch.StartNew();
        ToolResult result = target.CompileAndRun(probe.Source, [headersDirectory]);
        Assert.True(result.ExitCode == 0, "the probe failed: " + result.CommandLine + "\n" + result.StandardError + result.StandardOutput);

        var actual = new Dictionary<string, string>();
        foreach (string line in result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            int space = line.IndexOf(' ');
            actual[line[..space]] = line[(space + 1)..];
        }

        var mismatches = new List<string>();
        foreach (LayoutCheck check in probe.Checks)
        {
            if (!actual.TryGetValue(check.Label, out string? value))
            {
                mismatches.Add(check.Label + ": the C compiler printed nothing");
            }
            else if (value != check.Expected)
            {
                mismatches.Add(check.Label + ": imported " + check.Expected + ", C compiler " + value);
            }
        }

        TestContext.Current.TestOutputHelper?.WriteLine(
            setName + " " + triple + ": " + string.Join(", ", probe.Subjects.OrderBy(p => p.Key).Select(p => p.Value + " " + p.Key)) + "; " + probe.Checks.Count + " checks, " + probe.Skipped.Count + " skipped, " + watch.ElapsedMilliseconds + " ms");
        foreach (string skipped in probe.Skipped)
        {
            TestContext.Current.TestOutputHelper?.WriteLine("skipped " + skipped);
        }

        Assert.True(probe.Subjects.GetValueOrDefault(LayoutGroup.Record) + probe.Subjects.GetValueOrDefault(LayoutGroup.Constant) > 0, "nothing was compared");
        Assert.True(mismatches.Count == 0, mismatches.Count + " mismatches:\n" + string.Join("\n", mismatches));
    }
}
