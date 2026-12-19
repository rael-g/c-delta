using CDelta.Toolchain;

namespace CDelta.Toolchain.Tests;

public sealed class CMakeToolchainFileTests
{
    private const string Directory = "/cache/toolchains/id";
    private const string ZigCache = "/cache/zig";

    private static readonly FakeProcessRunner _runner = new((_, _) => new ToolResult(0, string.Empty, string.Empty, string.Empty));

    private static string Content(IToolchainProvider provider, string target, bool windows = false, IDictionary<string, string>? scripts = null) =>
        CMakeToolchainFile.Content(provider, target, Directory, windows, scripts ?? new Dictionary<string, string>());

    private static ZigProvider Zig(string? requested = null) =>
        new(_runner, "/opt/zig/zig", requested, new ZigCaches("/local", ZigCache));

    [Fact]
    public void ClangToolchainNamesItsProgramsAndTriple()
    {
        string content = Content(new ClangProvider(_runner, "/usr/bin/clang-19"), "aarch64-linux-gnu");

        Assert.Contains("set(CMAKE_SYSTEM_NAME \"Linux\")\n", content);
        Assert.Contains("set(CMAKE_SYSTEM_PROCESSOR \"aarch64\")\n", content);
        Assert.Contains("set(CMAKE_C_COMPILER \"/usr/bin/clang-19\")\n", content);
        Assert.Contains("set(CMAKE_CXX_COMPILER \"/usr/bin/clang++-19\")\n", content);
        Assert.Contains("set(CMAKE_ASM_COMPILER \"/usr/bin/clang-19\")\n", content);
        Assert.Contains("set(CMAKE_C_COMPILER_TARGET \"aarch64-unknown-linux-gnu\")\n", content);
        Assert.Contains("set(CMAKE_CXX_COMPILER_TARGET \"aarch64-unknown-linux-gnu\")\n", content);
        Assert.Contains("CMAKE_AR", content);
        Assert.Contains("CMAKE_RANLIB", content);
        Assert.DoesNotContain("CMAKE_SYSROOT", content);
        Assert.DoesNotContain("CMAKE_BUILD_TYPE", content);
    }

    [Fact]
    public void ClangSysrootIsSetOnlyWhenTheToolchainUsesOne()
    {
        string content = Content(new ClangProvider(_runner, "/usr/bin/clang", "/usr/aarch64-linux-gnu"), "aarch64-linux-gnu");

        Assert.Contains("set(CMAKE_SYSROOT \"/usr/aarch64-linux-gnu\")\n", content);
    }

    [Fact]
    public void GccToolchainNamesItsCompilersAndNoTarget()
    {
        string content = Content(new GccProvider(_runner, "/usr/bin/gcc-14"), "x86_64-linux-gnu");

        Assert.Contains("set(CMAKE_C_COMPILER \"/usr/bin/gcc-14\")\n", content);
        Assert.Contains("set(CMAKE_CXX_COMPILER \"/usr/bin/g++-14\")\n", content);
        Assert.Contains("set(CMAKE_SYSTEM_PROCESSOR \"x86_64\")\n", content);
        Assert.DoesNotContain("COMPILER_TARGET", content);
    }

    [Fact]
    public void ZigCrossTargetUsesScriptsBesideTheFile()
    {
        var scripts = new Dictionary<string, string>();

        string content = Content(Zig(), "aarch64-linux-gnu", scripts: scripts);

        Assert.Contains("set(CMAKE_C_COMPILER \"" + Directory + "/cc\")\n", content);
        Assert.Contains("set(CMAKE_CXX_COMPILER \"" + Directory + "/c++\")\n", content);
        Assert.Contains("set(CMAKE_ASM_COMPILER \"" + Directory + "/cc\")\n", content);
        Assert.Contains("set(CMAKE_AR \"" + Directory + "/ar\")\n", content);
        Assert.Contains("set(CMAKE_RANLIB \"" + Directory + "/ranlib\")\n", content);
        Assert.DoesNotContain("COMPILER_TARGET", content);
        Assert.Equal("#!/bin/sh\nexport ZIG_GLOBAL_CACHE_DIR='/cache/zig'\nexec '/opt/zig/zig' cc '-target' 'aarch64-linux-gnu' \"$@\"\n", scripts["cc"]);
        Assert.Equal("#!/bin/sh\nexport ZIG_GLOBAL_CACHE_DIR='/cache/zig'\nexec '/opt/zig/zig' c++ '-target' 'aarch64-linux-gnu' \"$@\"\n", scripts["c++"]);
        Assert.Equal("#!/bin/sh\nexport ZIG_GLOBAL_CACHE_DIR='/cache/zig'\nexec '/opt/zig/zig' ar \"$@\"\n", scripts["ar"]);
        Assert.Equal("#!/bin/sh\nexport ZIG_GLOBAL_CACHE_DIR='/cache/zig'\nexec '/opt/zig/zig' ranlib \"$@\"\n", scripts["ranlib"]);
    }

    [Fact]
    public void ZigWindowsTargetIsWindowsAndWindowsHostWritesCmdScripts()
    {
        var scripts = new Dictionary<string, string>();

        string content = Content(Zig(), "x86_64-windows-gnu", windows: true, scripts: scripts);

        Assert.Contains("set(CMAKE_SYSTEM_NAME \"Windows\")\n", content);
        Assert.Contains("set(CMAKE_C_COMPILER \"" + Directory + "/cc.cmd\")\n", content);
        Assert.Equal("@echo off\r\nset \"ZIG_GLOBAL_CACHE_DIR=/cache/zig\"\r\n\"/opt/zig/zig\" cc \"-target\" \"x86_64-windows-gnu\" %*\r\n", scripts["cc.cmd"]);
        Assert.DoesNotContain("CMAKE_TRY_COMPILE_TARGET_TYPE", content);
    }

    [Fact]
    public void FreestandingTargetIsGenericAndTriesStaticLibraries()
    {
        string content = Content(Zig(), "thumbv7em-none-eabihf");

        Assert.Contains("set(CMAKE_SYSTEM_NAME \"Generic\")\n", content);
        Assert.Contains("set(CMAKE_SYSTEM_PROCESSOR \"arm\")\n", content);
        Assert.Contains("set(CMAKE_TRY_COMPILE_TARGET_TYPE STATIC_LIBRARY)\n", content);
        Assert.Contains("set(CMAKE_TRY_COMPILE_TARGET_TYPE STATIC_LIBRARY)\n", Content(Zig(), "x86_64-freestanding-none"));
    }

    [Fact]
    public void ClangFreestandingTargetCarriesItsArchitectureFlags()
    {
        string content = Content(new ClangProvider(_runner, "/usr/bin/clang"), "riscv32imac-none-elf");

        Assert.Contains("set(CMAKE_C_COMPILER_TARGET \"riscv32-unknown-none-elf\")\n", content);
        Assert.Contains("set(CMAKE_C_FLAGS_INIT \"-march=rv32imac\")\n", content);
    }

    [Fact]
    public void FindRootModesKeepACrossBuildAwayFromTheHost()
    {
        string content = Content(Zig(), "aarch64-linux-gnu");

        Assert.Contains("set(CMAKE_FIND_ROOT_PATH_MODE_LIBRARY ONLY)\n", content);
        Assert.Contains("set(CMAKE_FIND_ROOT_PATH_MODE_INCLUDE ONLY)\n", content);
        Assert.Contains("set(CMAKE_FIND_ROOT_PATH_MODE_PACKAGE ONLY)\n", content);
        Assert.Contains("set(CMAKE_FIND_ROOT_PATH_MODE_PROGRAM NEVER)\n", content);
    }

    [Fact]
    public void ThePathDependsOnlyOnToolchainVersionAndTarget()
    {
        string root = "/cache/toolchains";
        string path = CMakeToolchainFile.Directory(root, Zig(), "0.16.0", "aarch64-linux-gnu");

        Assert.Equal(path, CMakeToolchainFile.Directory(root, Zig(), "0.16.0", "aarch64-linux-gnu"));
        Assert.NotEqual(path, CMakeToolchainFile.Directory(root, Zig(), "0.16.1", "aarch64-linux-gnu"));
        Assert.NotEqual(path, CMakeToolchainFile.Directory(root, Zig(), "0.16.0", "x86_64-linux-gnu"));
        Assert.NotEqual(path, CMakeToolchainFile.Directory(root, new ClangProvider(_runner, "clang"), "0.16.0", "aarch64-linux-gnu"));
        string id = Path.GetFileName(path);
        Assert.Equal(16, id.Length);
        Assert.Matches("^[0-9a-f]{16}$", id);
    }

    [Fact]
    public void WritingTwiceKeepsTheFileAndScriptsInPlace()
    {
        string root = Path.Combine(Path.GetTempPath(), "cdelta-toolchain-" + Guid.NewGuid().ToString("N"));
        try
        {
            string first = CMakeToolchainFile.Write(root, Zig(), "0.16.0", "aarch64-linux-gnu", false);
            string second = CMakeToolchainFile.Write(root, Zig(), "0.16.0", "aarch64-linux-gnu", false);

            Assert.Equal(first, second);
            Assert.StartsWith("set(CMAKE_SYSTEM_NAME", File.ReadAllText(first));
            Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(first)!, "cc")));
        }
        finally
        {
            System.IO.Directory.Delete(root, true);
        }
    }
}
