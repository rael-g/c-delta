using System.Text;
using System.Text.Json;
using CDelta.Core;
using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class ToolchainCommand
{
    private const int Success = 0;
    private const int CompileErrors = 1;
    private const int InvalidInvocation = 2;
    private const string NativeTarget = "native";
    private const string DefaultToolchain = "auto";

    public static int Run(IProcessRunner runner, IReadOnlyList<string> args)
    {
        string target = NativeTarget;
        bool json = false;
        bool cmake = false;
        for (int i = 0; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "--json":
                    json = true;
                    break;
                case "--cmake":
                    cmake = true;
                    break;
                case "--target" when i + 1 < args.Count:
                    target = args[++i];
                    break;
                default:
                    Console.Error.WriteLine(CommandLine.Usage);
                    return InvalidInvocation;
            }
        }

        string? resolved = target == NativeTarget ? HostTarget.Resolve() : TargetTriples.WithoutGlibcVersion(target);
        var diagnostics = new DiagnosticBag();
        if (resolved is null || !TargetTable.TryGet(resolved, out _))
        {
            diagnostics.Add(DiagnosticCode.CD0006, new Location("cdc", 0, 0), new Note(null, "target " + target));
            DiagnosticStream.Write(diagnostics.Items.Select(DiagnosticFormatter.Format));
            return CompileErrors;
        }

        string? zigTarget = target == NativeTarget ? NativeTarget : TargetTriples.HasGlibcVersion(target) ? target : null;
        ZigCaches caches = BuildPaths.ZigForProbe(Environment.GetEnvironmentVariable);
        IToolchainProvider? provider = ToolchainSelector.Select(DefaultToolchain, resolved, resolved == HostTarget.Resolve(), runner, Environment.GetEnvironmentVariable, PathSearch.Find, diagnostics, zigTarget, caches);
        if (provider is null)
        {
            DiagnosticStream.Write(diagnostics.Items.Select(DiagnosticFormatter.Format));
            return CompileErrors;
        }

        provider.MeetsMinimumVersion(out string version);
        IReadOnlyList<string> includes = provider.SystemIncludeDirectories(resolved);
        caches.RemoveLocal();
        string? cmakeFile = cmake
            ? CMakeToolchainFile.Write(BuildPaths.Toolchains(Environment.GetEnvironmentVariable), provider, version, resolved, OperatingSystem.IsWindows())
            : null;
        if (cmakeFile is not null && !json)
        {
            Console.Out.Write(cmakeFile + "\n");
            return Success;
        }

        Console.Out.Write(json ? Json(resolved, provider, version, includes, cmakeFile) : Text(resolved, provider, version, includes));
        return Success;
    }

    private static string Text(string target, IToolchainProvider provider, string version, IReadOnlyList<string> includes)
    {
        var text = new StringBuilder();
        text.Append("target: ").Append(target).Append('\n');
        text.Append("toolchain: ").Append(provider.Name).Append('\n');
        text.Append("executable: ").Append(provider.Executable).Append('\n');
        text.Append("version: ").Append(version).Append('\n');
        foreach (string directory in includes)
        {
            text.Append("include: ").Append(directory).Append('\n');
        }

        return text.ToString();
    }

    private static string Json(string target, IToolchainProvider provider, string version, IReadOnlyList<string> includes, string? cmakeFile)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("target", target);
            writer.WriteString("toolchain", provider.Name);
            writer.WriteString("executable", provider.Executable);
            writer.WriteString("version", version);
            writer.WriteStartArray("includeDirectories");
            foreach (string directory in includes)
            {
                writer.WriteStringValue(directory);
            }

            writer.WriteEndArray();
            if (cmakeFile is not null)
            {
                writer.WriteString("cmakeToolchainFile", cmakeFile);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.ToArray()) + "\n";
    }
}
