using CDelta.Diagnostics;

namespace CDelta.Toolchain;

public static class ToolchainSelector
{
    private const string Auto = "auto";
    private const string SysrootPrefix = "CDELTA_SYSROOT_";

    public static string SysrootVariable(string target) => SysrootPrefix + target.ToUpperInvariant().Replace('-', '_');

    public static IToolchainProvider? Select(
        string preference,
        string target,
        bool isHost,
        IProcessRunner runner,
        Func<string, string?> environment,
        Func<string, string?> findOnPath,
        DiagnosticBag diagnostics,
        string? zigTarget = null,
        ZigCaches? zigCaches = null)
    {
        string? sysroot = isHost ? null : environment(SysrootVariable(target));
        IToolchainProvider? Zig() => (environment("CDELTA_ZIG") ?? findOnPath("zig")) is { } zig ? new ZigProvider(runner, zig, zigTarget, zigCaches) : null;
        IToolchainProvider? Clang() => (isHost || sysroot is not null) && (environment("CDELTA_CLANG") ?? findOnPath("clang")) is { } clang ? new ClangProvider(runner, clang, sysroot) : null;
        IToolchainProvider? Gcc() => isHost && (environment("CDELTA_GCC") ?? findOnPath("gcc")) is { } gcc ? new GccProvider(runner, gcc) : null;
        IEnumerable<Func<IToolchainProvider?>> order = preference switch
        {
            "zig" => [Zig],
            "clang" => [Clang],
            "gcc" => [Gcc],
            Auto when isHost && target.Contains("-linux-", StringComparison.Ordinal) => [Clang, Gcc, Zig],
            Auto when isHost => [Clang, Zig],
            Auto when sysroot is not null => [Zig, Clang],
            Auto => [Zig],
            _ => [],
        };
        List<IToolchainProvider> candidates = [.. order.Select(find => find()).OfType<IToolchainProvider>()];

        foreach (IToolchainProvider candidate in candidates)
        {
            if (candidate.SupportsTarget(target) && candidate.MeetsMinimumVersion(out _))
            {
                return candidate;
            }
        }

        diagnostics.Add(
            DiagnosticCode.CD0002,
            new Location("cdc", 0, 0),
            new Note(null, "target " + target + ", toolchain " + preference));
        return null;
    }
}
