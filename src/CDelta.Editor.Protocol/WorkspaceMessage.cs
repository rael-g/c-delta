using System.Text.Json.Nodes;
using CDelta.Frontend.CSharp;

namespace CDelta.Editor.Protocol;

/// <summary>The notification that tells the editor program what a package is bound against.</summary>
public static class WorkspaceMessage
{
    public const string Method = "cdelta/workspace";

    /// <summary>The parameters for a package; a file in <paramref name="overlays"/> carries its text.</summary>
    public static JsonObject ToJson(string workspace, BindingInputs inputs, IReadOnlyDictionary<string, string> overlays)
    {
        var texts = new JsonObject();
        var packages = new JsonArray();
        foreach (SourcePackage package in inputs.Dependencies)
        {
            packages.Add(new JsonObject
            {
                ["name"] = package.Name,
                ["references"] = new JsonArray([.. package.References.Select(name => JsonValue.Create(name))]),
                ["files"] = Files(package.Sources, overlays, texts),
            });
        }

        return new JsonObject
        {
            ["workspace"] = workspace,
            ["corelib"] = inputs.Corelib,
            ["package"] = inputs.Package,
            ["symbols"] = new JsonArray([.. inputs.Symbols.Select(name => JsonValue.Create(name))]),
            ["packages"] = packages,
            ["files"] = Files(inputs.Sources, overlays, texts),
            ["overlays"] = texts,
        };
    }

    /// <summary>The workspace name and the inputs, reading from disk every file without an overlay.</summary>
    public static (string Workspace, BindingInputs Inputs) FromJson(JsonNode parameters)
    {
        JsonObject overlays = parameters["overlays"]!.AsObject();
        List<SourceInput> Read(JsonNode? files) =>
            [.. files!.AsArray().Select(node => node!.GetValue<string>()).Select(path => new SourceInput(path, path, overlays[path]?.GetValue<string>() ?? File.ReadAllText(path)))];

        var packages = new List<SourcePackage>();
        foreach (JsonNode? package in parameters["packages"]!.AsArray())
        {
            packages.Add(new SourcePackage(
                package!["name"]!.GetValue<string>(),
                Read(package["files"]),
                [.. package["references"]!.AsArray().Select(node => node!.GetValue<string>())]));
        }

        return (
            parameters["workspace"]!.GetValue<string>(),
            new BindingInputs(
                parameters["corelib"]!.GetValue<string>(),
                parameters["package"]!.GetValue<string>(),
                [.. parameters["symbols"]!.AsArray().Select(node => node!.GetValue<string>())],
                Read(parameters["files"]),
                packages));
    }

    private static JsonArray Files(IReadOnlyList<SourceInput> sources, IReadOnlyDictionary<string, string> overlays, JsonObject texts)
    {
        var files = new JsonArray();
        foreach (SourceInput source in sources)
        {
            files.Add(source.FullPath);
            if (overlays.TryGetValue(source.FullPath, out string? text))
            {
                texts[source.FullPath] = text;
            }
        }

        return files;
    }
}
