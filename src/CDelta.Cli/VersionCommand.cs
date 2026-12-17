using System.Reflection;
using CDelta.Diagnostics;
using CDelta.Driver;
using CDelta.Frontend.C;
using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class VersionCommand
{
    private const string NoToolchain = "none";

    public static int Run(IProcessRunner runner)
    {
        string compiler = typeof(VersionCommand).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        string corelib = AssemblyName.GetAssemblyName(LibraryLocator.Corelib(Environment.GetEnvironmentVariable)).Version!.ToString();
        string roslyn = typeof(Microsoft.CodeAnalysis.Compilation).Assembly.GetName().Version!.ToString();
        Console.Out.Write("cdc " + compiler + "\n");
        Console.Out.Write("corelib " + corelib + "\n");
        Console.Out.Write("roslyn " + roslyn + "\n");
        Console.Out.Write("libclang " + CHeaderReader.LibclangVersion() + "\n");
        string? host = HostTarget.Resolve();
        ZigCaches caches = BuildPaths.ZigForProbe(Environment.GetEnvironmentVariable);
        IToolchainProvider? provider = host is null ? null : ToolchainSelector.Select("auto", host, true, runner, Environment.GetEnvironmentVariable, PathSearch.Find, new DiagnosticBag(), null, caches);
        string version = string.Empty;
        provider?.MeetsMinimumVersion(out version);
        caches.RemoveLocal();
        Console.Out.Write("toolchain " + (provider is null ? NoToolchain : provider.Name + " " + version) + "\n");
        return 0;
    }
}
