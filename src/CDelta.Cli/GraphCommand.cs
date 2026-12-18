using System.Text;
using System.Text.Json;
using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class GraphCommand
{
    private const int Success = 0;
    private const int Failure = 1;
    private const int InvalidInvocation = 2;
    private const string JsonOption = "--json";
    private const string ProjectPattern = "*.csproj";
    private const char FieldSeparator = '\t';

    public static int Run(IProcessRunner runner, string[] args, string directory)
    {
        bool json = false;
        string? named = null;
        foreach (string argument in args.Skip(1))
        {
            if (argument == JsonOption)
            {
                json = true;
            }
            else if (!argument.StartsWith('-') && named is null)
            {
                named = argument;
            }
            else
            {
                Console.Error.WriteLine(CommandLine.Usage);
                return InvalidInvocation;
            }
        }

        var diagnostics = new DiagnosticBag();
        IReadOnlyList<ResolvedDependency>? graph = Project(named, directory, diagnostics) is { } project
            ? PackageGraph.Describe(runner, project, diagnostics)
            : null;
        if (graph is null)
        {
            DiagnosticStream.Write(diagnostics.Items.Select(DiagnosticFormatter.Format));
            return Failure;
        }

        Console.Out.Write(json ? Json(graph) : Text(graph));
        return Success;
    }

    private static string? Project(string? named, string directory, DiagnosticBag diagnostics)
    {
        string full = Path.GetFullPath(named ?? string.Empty, directory);
        if (named is not null && File.Exists(full))
        {
            return full;
        }

        if (Directory.Exists(full) && Directory.GetFiles(full, ProjectPattern) is [var only])
        {
            return only;
        }

        diagnostics.Add(DiagnosticCode.CD0001, new Location(full, 0, 0), new Note(null, "the directory needs exactly one project file"));
        return null;
    }

    private static string Text(IReadOnlyList<ResolvedDependency> graph)
    {
        var text = new StringBuilder();
        foreach (ResolvedDependency dependency in graph)
        {
            text.Append(dependency.Name).Append(FieldSeparator)
                .Append(dependency.Version).Append(FieldSeparator)
                .Append(dependency.Kind).Append(FieldSeparator)
                .Append(dependency.Linkage).Append(FieldSeparator)
                .Append(dependency.DecidedBy.Path).Append('(').Append(dependency.DecidedBy.Line).Append(")\n");
        }

        return text.ToString();
    }

    private static string Json(IReadOnlyList<ResolvedDependency> graph)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartArray();
            foreach (ResolvedDependency dependency in graph)
            {
                writer.WriteStartObject();
                writer.WriteString("name", dependency.Name);
                writer.WriteString("version", dependency.Version);
                writer.WriteString("kind", dependency.Kind);
                writer.WriteString("linkage", dependency.Linkage);
                writer.WriteStartObject("decidedBy");
                writer.WriteString("path", dependency.DecidedBy.Path);
                writer.WriteNumber("line", dependency.DecidedBy.Line);
                writer.WriteEndObject();
                writer.WriteStartArray("via");
                foreach (string name in dependency.Via)
                {
                    writer.WriteStringValue(name);
                }

                writer.WriteEndArray();
                writer.WriteEndObject();
            }

            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }
}
