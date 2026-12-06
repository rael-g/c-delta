using System.Runtime.InteropServices;
using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Frontend.C.Tests.Layout;

internal sealed class LayoutTarget
{
    public const string HostTriple = "x86_64-linux-gnu";
    public const string AArch64Triple = "aarch64-linux-gnu";
    public const string WindowsTriple = "x86_64-windows-gnu";
    private const string SysrootVariable = "CDELTA_SYSROOT_AARCH64_LINUX_GNU";
    private const string DefaultSysroot = "/usr/aarch64-linux-gnu";

    private LayoutTarget(string triple, IToolchainProvider provider, string runner, string[] runnerArguments)
    {
        Triple = triple;
        Provider = provider;
        Runner = runner;
        RunnerArguments = runnerArguments;
    }

    public string Triple { get; }

    public IToolchainProvider Provider { get; }

    private string Runner { get; }

    private string[] RunnerArguments { get; }

    public static LayoutTarget? Find(string triple)
    {
        bool host = triple == HostTriple && RuntimeInformation.ProcessArchitecture == Architecture.X64 && OperatingSystem.IsLinux();
        (string, string[])? runner = host ? (string.Empty, []) : RunnerFor(triple);
        if (runner is null)
        {
            return null;
        }

        IToolchainProvider? provider = ToolchainSelector.Select("auto", triple, host, new ProcessRunner(), Environment.GetEnvironmentVariable, PathSearch.Find, new DiagnosticBag());
        return provider is null ? null : new LayoutTarget(triple, provider, runner.Value.Item1, runner.Value.Item2);
    }

    private static (string, string[])? RunnerFor(string triple)
    {
        if (!OperatingSystem.IsLinux())
        {
            return null;
        }

        if (triple == AArch64Triple && PathSearch.Find("qemu-aarch64") is { } qemu)
        {
            string sysroot = Environment.GetEnvironmentVariable(SysrootVariable) ?? DefaultSysroot;
            return Directory.Exists(sysroot) ? (qemu, ["-L", sysroot]) : null;
        }

        return triple == WindowsTriple && PathSearch.Find("wine") is { } wine ? (wine, []) : null;
    }

    public ToolResult CompileAndRun(string source, IReadOnlyList<string> includeDirectories)
    {
        string directory = Path.Combine(Path.GetTempPath(), "cdelta-layout-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string c = Path.Combine(directory, "probe.c");
            string obj = Path.Combine(directory, "probe.o");
            string exe = Path.Combine(directory, Triple == WindowsTriple ? "probe.exe" : "probe");
            File.WriteAllText(c, source);
            ToolResult compiled = Provider.Compile(new CompileRequest(c, obj, Triple, OptimizeMode.Debug, includeDirectories, []));
            if (compiled.ExitCode != 0)
            {
                return compiled;
            }

            ToolResult linked = Provider.Link(new LinkRequest([obj], exe, Triple, OptimizeMode.Debug, []));
            if (linked.ExitCode != 0)
            {
                return linked;
            }

            var environment = new Dictionary<string, string> { ["WINEDEBUG"] = "-all" };
            ToolResult run = Runner.Length == 0
                ? new ProcessRunner().Run(exe, [], environment)
                : new ProcessRunner().Run(Runner, [.. RunnerArguments, exe], environment);
            return run with { StandardOutput = run.StandardOutput.Replace("\r\n", "\n", StringComparison.Ordinal) };
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
