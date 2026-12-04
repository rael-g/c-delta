using CDelta.Toolchain;

namespace CDelta.Driver;

public static class TestRunners
{
    public const string Direct = "";

    private const string QemuPrefix = "qemu-";
    private const string Wine = "wine";
    private const string LinuxMarker = "-linux-";
    private const string WindowsMarker = "-windows-";
    private const string MuslAbi = "musl";
    private const string DefaultSysroots = "/usr/";

    public static string? Resolve(string target, string? host, string? declared, Func<string, string?> environment, Func<string, string?> findOnPath, Func<string, bool> directoryExists)
    {
        if (target == host)
        {
            return Direct;
        }

        if (declared is not null)
        {
            return declared;
        }

        if (host is null || !host.Contains(LinuxMarker, StringComparison.Ordinal))
        {
            return null;
        }

        string architecture = target[..target.IndexOf('-', StringComparison.Ordinal)];
        if (target.Contains(WindowsMarker, StringComparison.Ordinal))
        {
            return findOnPath(Wine) is null ? null : Wine;
        }

        if (!target.Contains(LinuxMarker, StringComparison.Ordinal))
        {
            return null;
        }

        if (host.StartsWith(architecture + "-", StringComparison.Ordinal))
        {
            return target.EndsWith(MuslAbi, StringComparison.Ordinal) ? Direct : null;
        }

        string emulator = QemuPrefix + architecture;
        string sysroot = environment(ToolchainSelector.SysrootVariable(target)) ?? DefaultSysroots + target;
        return findOnPath(emulator) is not null && directoryExists(sysroot) ? emulator + " -L '" + sysroot + "'" : null;
    }
}
