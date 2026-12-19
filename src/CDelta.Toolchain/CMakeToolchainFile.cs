using System.Security.Cryptography;
using System.Text;

namespace CDelta.Toolchain;

public static class CMakeToolchainFile
{
    public const string FileName = "toolchain.cmake";

    private const int IdLength = 16;
    private const string ZigGlobalCacheVariable = "ZIG_GLOBAL_CACHE_DIR";
    private const string Shebang = "#!/bin/sh\n";
    private const UnixFileMode ScriptPermissions = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
        | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;

    private static readonly string[] _systemsWithoutOs = ["freestanding", "none"];

    public static string Id(string toolchain, string version, string target)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', toolchain, version, target)));
        return Convert.ToHexString(hash).ToLowerInvariant()[..IdLength];
    }

    public static string Directory(string root, IToolchainProvider provider, string version, string target) =>
        Path.Combine(root, Id(provider.Name, version, provider.TargetSpelling(target)));

    public static string Write(string root, IToolchainProvider provider, string version, string target, bool windowsHost)
    {
        string directory = Directory(root, provider, version, target);
        System.IO.Directory.CreateDirectory(directory);
        var scripts = new Dictionary<string, string>();
        string content = Content(provider, target, directory, windowsHost, scripts);
        foreach ((string name, string text) in scripts)
        {
            WriteIfChanged(Path.Combine(directory, name), text, executable: true);
        }

        string path = Path.Combine(directory, FileName);
        WriteIfChanged(path, content, executable: false);
        System.IO.Directory.SetLastWriteTimeUtc(directory, DateTime.UtcNow);
        return path;
    }

    public static string Content(IToolchainProvider provider, string target, string directory, bool windowsHost, IDictionary<string, string> scripts)
    {
        string[] parts = target.Split('-');
        string system = parts.Length > 1 ? parts[1] : string.Empty;
        bool noOs = Array.IndexOf(_systemsWithoutOs, system) >= 0;
        var text = new StringBuilder();
        Set(text, "CMAKE_SYSTEM_NAME", SystemName(system));
        Set(text, "CMAKE_SYSTEM_PROCESSOR", Processor(parts[0]));
        switch (provider)
        {
            case ZigProvider zig:
                ZigPrograms(text, zig, target, directory, windowsHost, scripts);
                break;
            case ClangProvider clang:
                Set(text, "CMAKE_C_COMPILER", Slashes(clang.Executable));
                Set(text, "CMAKE_CXX_COMPILER", Slashes(clang.CxxExecutable));
                Set(text, "CMAKE_ASM_COMPILER", Slashes(clang.Executable));
                Set(text, "CMAKE_AR", Slashes(clang.ArchiverExecutable));
                Set(text, "CMAKE_RANLIB", Slashes(clang.RanlibExecutable));
                string triple = TargetTriples.ClangTriple(target)!;
                Set(text, "CMAKE_C_COMPILER_TARGET", triple);
                Set(text, "CMAKE_CXX_COMPILER_TARGET", triple);
                string[] extra = [.. TargetTriples.ClangArguments(target).Skip(1)];
                if (extra.Length > 0)
                {
                    Set(text, "CMAKE_C_FLAGS_INIT", string.Join(' ', extra));
                    Set(text, "CMAKE_CXX_FLAGS_INIT", string.Join(' ', extra));
                    Set(text, "CMAKE_ASM_FLAGS_INIT", string.Join(' ', extra));
                }

                if (clang.Sysroot is { } sysroot)
                {
                    Set(text, "CMAKE_SYSROOT", Slashes(sysroot));
                }

                break;
            case GccProvider gcc:
                Set(text, "CMAKE_C_COMPILER", Slashes(gcc.Executable));
                Set(text, "CMAKE_CXX_COMPILER", Slashes(gcc.CxxExecutable));
                Set(text, "CMAKE_ASM_COMPILER", Slashes(gcc.Executable));
                Set(text, "CMAKE_AR", Slashes(PathSearch.Find("ar") ?? "ar"));
                Set(text, "CMAKE_RANLIB", Slashes(PathSearch.Find("ranlib") ?? "ranlib"));
                break;
        }

        text.Append("set(CMAKE_FIND_ROOT_PATH_MODE_LIBRARY ONLY)\n");
        text.Append("set(CMAKE_FIND_ROOT_PATH_MODE_INCLUDE ONLY)\n");
        text.Append("set(CMAKE_FIND_ROOT_PATH_MODE_PACKAGE ONLY)\n");
        text.Append("set(CMAKE_FIND_ROOT_PATH_MODE_PROGRAM NEVER)\n");
        if (noOs)
        {
            text.Append("set(CMAKE_TRY_COMPILE_TARGET_TYPE STATIC_LIBRARY)\n");
        }

        return text.ToString();
    }

    private static void ZigPrograms(StringBuilder text, ZigProvider zig, string target, string directory, bool windowsHost, IDictionary<string, string> scripts)
    {
        string[] arguments = [.. zig.Arguments(target)];
        string Script(string name, string subcommand, bool withTarget)
        {
            string file = name + (windowsHost ? ".cmd" : string.Empty);
            scripts[file] = windowsHost
                ? WindowsScript(zig, subcommand, withTarget ? arguments : [])
                : PosixScript(zig, subcommand, withTarget ? arguments : []);
            return Slashes(Path.Combine(directory, file));
        }

        string cc = Script("cc", "cc", true);
        Set(text, "CMAKE_C_COMPILER", cc);
        Set(text, "CMAKE_CXX_COMPILER", Script("c++", "c++", true));
        Set(text, "CMAKE_ASM_COMPILER", cc);
        Set(text, "CMAKE_AR", Script("ar", "ar", false));
        Set(text, "CMAKE_RANLIB", Script("ranlib", "ranlib", false));
    }

    private static string PosixScript(ZigProvider zig, string subcommand, string[] arguments)
    {
        var script = new StringBuilder(Shebang);
        if (zig.GlobalCache is { } cache)
        {
            script.Append("export ").Append(ZigGlobalCacheVariable).Append('=').Append(Quote(cache)).Append('\n');
        }

        script.Append("exec ").Append(Quote(zig.Executable)).Append(' ').Append(subcommand);
        foreach (string argument in arguments)
        {
            script.Append(' ').Append(Quote(argument));
        }

        return script.Append(" \"$@\"\n").ToString();
    }

    private static string WindowsScript(ZigProvider zig, string subcommand, string[] arguments)
    {
        var script = new StringBuilder("@echo off\r\n");
        if (zig.GlobalCache is { } cache)
        {
            script.Append("set \"").Append(ZigGlobalCacheVariable).Append('=').Append(cache).Append("\"\r\n");
        }

        script.Append('"').Append(zig.Executable).Append("\" ").Append(subcommand);
        foreach (string argument in arguments)
        {
            script.Append(" \"").Append(argument).Append('"');
        }

        return script.Append(" %*\r\n").ToString();
    }

    private static string SystemName(string system) => system switch
    {
        "linux" => "Linux",
        "windows" => "Windows",
        "macos" => "Darwin",
        _ => "Generic",
    };

    private static string Processor(string architecture)
    {
        if (architecture.StartsWith("thumb", StringComparison.Ordinal))
        {
            return "arm";
        }

        return architecture.StartsWith("riscv32", StringComparison.Ordinal) ? "riscv32" : architecture;
    }

    private static void Set(StringBuilder text, string name, string value) =>
        text.Append("set(").Append(name).Append(" \"").Append(value.Replace("\\", "\\\\").Replace("\"", "\\\"")).Append("\")\n");

    private static string Slashes(string path) => path.Replace('\\', '/');

    private static string Quote(string value) => "'" + value.Replace("'", "'\\''") + "'";

    private static void WriteIfChanged(string path, string text, bool executable)
    {
        if (!File.Exists(path) || File.ReadAllText(path) != text)
        {
            string temporary = path + ".tmp" + Environment.ProcessId;
            File.WriteAllText(temporary, text);
            if (executable && !OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(temporary, ScriptPermissions);
            }

            File.Move(temporary, path, true);
        }
    }
}
