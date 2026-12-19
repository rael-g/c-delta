using CDelta.Toolchain;
using System.Xml.Linq;

namespace CDelta.Driver;

public static class HostBuilds
{
    public const string Mode = "ReleaseFast";
    public const string ItemsFile = "host-tools.proj";

    private const string NativeTarget = "native";
    private const string DefaultToolchain = "auto";
    private const string ExeOutputType = "Exe";
    private const string ItemName = "HostTool";
    private const string PathMetadata = "Path";
    private const string ReturnTarget = "CDeltaHostToolItems";

    public static IReadOnlyList<(string Name, string Path)>? Build(IProcessRunner runner, Func<string, string?> environment, ProjectPlan plan, List<string> messages, Dictionary<string, string>? compiled = null)
    {
        List<(string Name, string Path)>? tools = Compile(runner, environment, plan, messages, compiled ?? []);
        if (tools is null)
        {
            return null;
        }

        string directory = BuildPaths.ProjectIntermediate(plan);
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, ItemsFile), Items(tools));
        return tools;
    }

    private static List<(string Name, string Path)>? Compile(IProcessRunner runner, Func<string, string?> environment, ProjectPlan plan, List<string> messages, Dictionary<string, string> compiled)
    {
        var built = new List<(string Name, string Path)>();
        foreach (HostTool tool in plan.HostTools ?? [])
        {
            if (tool.Plan is not { } hosted)
            {
                continue;
            }

            if (!compiled.TryGetValue(hosted.ProjectPath, out string? output))
            {
                if (Compile(runner, environment, hosted, messages, compiled) is null)
                {
                    return null;
                }

                var options = new CompilerOptions(hosted.Sources, NativeTarget, Mode, null, hosted.Toolchain ?? DefaultToolchain, hosted.EmitC, null, false, false, hosted);
                BuildResult result = new BuildPipeline(runner, environment).Build(options);
                messages.AddRange(result.Messages);
                if (result.ExitCode != 0 || result.OutputPath is null)
                {
                    return null;
                }

                output = Path.GetFullPath(result.OutputPath);
                compiled[hosted.ProjectPath] = output;
            }

            if (hosted.OutputType is null or ExeOutputType)
            {
                built.Add((tool.Name, output!));
            }
        }

        return built;
    }

    private static string Items(IReadOnlyList<(string Name, string Path)> tools) =>
        new XDocument(new XElement(
            "Project",
            new XElement("ItemGroup", tools.Select(tool => new XElement(ItemName, new XAttribute("Include", tool.Name), new XAttribute(PathMetadata, tool.Path)))),
            new XElement("Target", new XAttribute("Name", ReturnTarget), new XAttribute("Returns", "@(" + ItemName + ")")))).ToString();
}
