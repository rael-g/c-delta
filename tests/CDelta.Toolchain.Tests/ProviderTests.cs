using CDelta.Diagnostics;
using CDelta.Toolchain;

namespace CDelta.Toolchain.Tests;

public sealed class ProviderTests
{
    private static ToolResult Ok(string output) => new(0, output, string.Empty, string.Empty);

    [Theory]
    [InlineData("0.15.1", true)]
    [InlineData("0.16.0", true)]
    [InlineData("0.15.0", false)]
    [InlineData("0.14.9", false)]
    public void ZigMinimumVersion(string reported, bool accepted)
    {
        var zig = new ZigProvider(new FakeProcessRunner((_, _) => Ok(reported + "\n")), "zig");

        Assert.Equal(accepted, zig.MeetsMinimumVersion(out string version));
        Assert.Equal(reported, version);
    }

    [Theory]
    [InlineData("Ubuntu clang version 18.1.3 (1ubuntu1)", true)]
    [InlineData("clang version 17.0.6", false)]
    public void ClangMinimumVersion(string banner, bool accepted)
    {
        var clang = new ClangProvider(new FakeProcessRunner((_, _) => Ok(banner + "\n")), "clang");

        Assert.Equal(accepted, clang.MeetsMinimumVersion(out _));
    }

    [Fact]
    public void ZigCompileCommandLine()
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var zig = new ZigProvider(runner, "zig");

        zig.Compile(new CompileRequest("a.c", "a.o", "aarch64-linux-gnu", OptimizeMode.Debug, ["inc"], ["X=1"]));

        Assert.Equal(
            ["cc", "-target", "aarch64-linux-gnu", "-c", "-std=c11", "-fno-strict-aliasing", "-ffp-contract=off", "-w", "-O0", "-g", "-fno-sanitize=undefined", "-Iinc", "-DX=1", "a.c", "-o", "a.o"],
            runner.Calls[0].Arguments);
    }

    [Fact]
    public void EveryZigRunReceivesBothCacheDirectories()
    {
        var runner = new FakeProcessRunner((_, _) => Ok("0.16.0"));
        var caches = new ZigCaches("/project/obj/cdelta/zig-local", "/user/cache/zig");
        var zig = new ZigProvider(runner, "zig", null, caches);

        zig.MeetsMinimumVersion(out _);
        zig.SystemIncludeDirectories("x86_64-linux-gnu");
        zig.Compile(new CompileRequest("a.c", "a.o", "x86_64-linux-gnu", OptimizeMode.Debug, [], []));
        zig.Archive(new ArchiveRequest(["a.o"], "a.a", "x86_64-linux-gnu"));
        zig.Link(new LinkRequest(["a.o"], "a", "x86_64-linux-gnu", OptimizeMode.Debug, []));

        Assert.Equal(5, runner.Environments.Count);
        Assert.All(runner.Environments, environment =>
        {
            Assert.Equal("/project/obj/cdelta/zig-local", environment["ZIG_LOCAL_CACHE_DIR"]);
            Assert.Equal("/user/cache/zig", environment["ZIG_GLOBAL_CACHE_DIR"]);
        });
    }

    [Theory]
    [InlineData("native")]
    [InlineData("x86_64-linux-gnu.2.34")]
    public void ZigReceivesTheRequestedTargetAsWritten(string requested)
    {
        var runner = new FakeProcessRunner((_, _) => Ok("0.16.0"));
        var bag = new DiagnosticBag();

        IToolchainProvider? provider = ToolchainSelector.Select("zig", "x86_64-linux-gnu", true, runner, _ => null, name => name, bag, requested);
        provider!.Compile(new CompileRequest("a.c", "a.o", "x86_64-linux-gnu", OptimizeMode.Debug, [], []));
        provider.Link(new LinkRequest(["a.o"], "a", "x86_64-linux-gnu", OptimizeMode.Debug, []));
        provider.SystemIncludeDirectories("x86_64-linux-gnu");

        IEnumerable<IReadOnlyList<string>> zigCalls = runner.Calls.Where(c => c.Arguments.Contains("-target")).Select(c => c.Arguments);
        Assert.Equal(3, zigCalls.Count());
        Assert.All(zigCalls, arguments => Assert.Equal(requested, arguments[arguments.ToList().IndexOf("-target") + 1]));
    }

    [Theory]
    [InlineData("x86_64-linux-gnu.2.34", "x86_64-linux-gnu", true)]
    [InlineData("aarch64-linux-gnu.2.17", "aarch64-linux-gnu", true)]
    [InlineData("x86_64-linux-gnu", "x86_64-linux-gnu", false)]
    [InlineData("x86_64-linux-musl", "x86_64-linux-musl", false)]
    public void AGlibcVersionIsPartOfTheAbiOnly(string written, string triple, bool versioned)
    {
        Assert.Equal(triple, TargetTriples.WithoutGlibcVersion(written));
        Assert.Equal(versioned, TargetTriples.HasGlibcVersion(written));
    }

    [Fact]
    public void ZigCompilesAndLinksCppWithItsCppDriver()
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var zig = new ZigProvider(runner, "zig");

        zig.Compile(new CompileRequest("a.cpp", "a.o", "x86_64-linux-gnu", OptimizeMode.Debug, [], [], null, true));
        zig.Link(new LinkRequest(["a.o"], "a", "x86_64-linux-gnu", OptimizeMode.Debug, [], null, null, true));

        Assert.Equal("c++", runner.Calls[0].Arguments[0]);
        Assert.DoesNotContain("-std=c11", runner.Calls[0].Arguments);
        Assert.Equal("c++", runner.Calls[1].Arguments[0]);
    }

    [Fact]
    public void ZigLinksAStaticNativeLibraryWithoutTheColonForm()
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var zig = new ZigProvider(runner, "zig");

        zig.Link(new LinkRequest(["a.o"], "a", "x86_64-linux-gnu", OptimizeMode.Debug, [], [new NativeLibrary("answer", true)], ["/prefix/lib"]));

        Assert.Equal(["-L/prefix/lib", "-Wl,-Bstatic", "-lanswer", "-Wl,-Bdynamic", "-Wl,-search_paths_first"], runner.Calls[0].Arguments.Skip(runner.Calls[0].Arguments.ToList().IndexOf("-L/prefix/lib")));
        Assert.DoesNotContain(runner.Calls[0].Arguments, argument => argument.StartsWith("-l:", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("zig")]
    [InlineData("clang")]
    [InlineData("gcc")]
    public void AStaticNativeLibraryFoundInALibraryDirectoryIsLinkedByPath(string provider)
    {
        string directory = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string archive = Path.Combine(directory, "libanswer.a");
            File.WriteAllText(archive, string.Empty);
            var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
            IToolchainProvider toolchain = provider switch
            {
                "zig" => new ZigProvider(runner, provider),
                "clang" => new ClangProvider(runner, provider),
                _ => new GccProvider(runner, provider),
            };

            toolchain.Link(new LinkRequest(["a.o"], "a", "x86_64-linux-gnu", OptimizeMode.Debug, [], [new NativeLibrary("answer", true)], [directory]));

            IReadOnlyList<string> arguments = runner.Calls[0].Arguments;
            Assert.Equal(["-L" + directory, archive], arguments.Skip(arguments.ToList().IndexOf("-L" + directory)));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Theory]
    [InlineData("clang", "clang++")]
    [InlineData("/usr/bin/clang", "/usr/bin/clang++")]
    [InlineData("/usr/bin/clang-18", "/usr/bin/clang++-18")]
    public void ClangUsesItsCppDriverForCpp(string executable, string expected)
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var clang = new ClangProvider(runner, executable);

        clang.Compile(new CompileRequest("a.cpp", "a.o", "x86_64-linux-gnu", OptimizeMode.Debug, [], [], null, true));
        clang.Compile(new CompileRequest("a.c", "a.o", "x86_64-linux-gnu", OptimizeMode.Debug, [], []));

        Assert.Equal(expected, runner.Calls[0].Executable);
        Assert.Equal(executable, runner.Calls[1].Executable);
    }

    [Theory]
    [InlineData("thumbv6m-none-eabi", "-target", "thumb-freestanding-eabi", "-mcpu=cortex_m0")]
    [InlineData("thumbv7em-none-eabihf", "-target", "thumb-freestanding-eabihf", "-mcpu=cortex_m4")]
    [InlineData("riscv32imac-none-elf", "-target", "riscv32-freestanding-none", "-mcpu=generic_rv32+m+a+c")]
    public void ZigCompilesForEmbeddedTargetsWithTheirCpu(string target, string flag, string triple, string cpu)
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var zig = new ZigProvider(runner, "zig");

        zig.Compile(new CompileRequest("a.c", "a.o", target, OptimizeMode.Debug, [], []));

        Assert.Equal(["cc", flag, triple, cpu, "-c"], runner.Calls[0].Arguments.Take(5));
    }

    [Fact]
    public void ClangCompilesForRiscvWithItsArchitecture()
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var clang = new ClangProvider(runner, "clang");

        clang.Compile(new CompileRequest("a.c", "a.o", "riscv32imac-none-elf", OptimizeMode.Debug, [], []));

        Assert.Equal(["--target=riscv32-unknown-none-elf", "-march=rv32imac", "-c"], runner.Calls[0].Arguments.Take(3));
    }

    [Fact]
    public void LinkPassesEntryScriptAndLinkerArguments()
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var clang = new ClangProvider(runner, "clang");

        clang.Link(new LinkRequest(["a.o"], "a", "x86_64-freestanding-none", OptimizeMode.Debug, [], null, null, false, "reset", "/p/link.ld", ["--gc-sections", "-Map=a.map"]));

        Assert.Equal(
            ["--target=x86_64-unknown-none-elf", "a.o", "-o", "a", "-Wl,--entry=reset", "-T", "/p/link.ld", "-Wl,--gc-sections", "-Wl,-Map=a.map"],
            runner.Calls[0].Arguments);
    }

    [Fact]
    public void AssemblyIsCompiledWithoutTheCStandard()
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var zig = new ZigProvider(runner, "zig");

        zig.Compile(new CompileRequest("a.s", "a.o", "x86_64-linux-gnu", OptimizeMode.Debug, [], [], null, false, true));

        Assert.Equal("cc", runner.Calls[0].Arguments[0]);
        Assert.DoesNotContain("-std=c11", runner.Calls[0].Arguments);
        Assert.Contains("a.s", runner.Calls[0].Arguments);
    }

    [Fact]
    public void ClangUsesItsOwnTriple()
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var clang = new ClangProvider(runner, "clang");

        clang.Compile(new CompileRequest("a.c", "a.o", "x86_64-windows-gnu", OptimizeMode.ReleaseFast, [], []));

        Assert.Contains("--target=x86_64-w64-windows-gnu", runner.Calls[0].Arguments);
        Assert.Contains("-O3", runner.Calls[0].Arguments);
        Assert.DoesNotContain("-g", runner.Calls[0].Arguments);
    }

    [Fact]
    public void LinkSkipsLibcAndPassesOtherLibraries()
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var zig = new ZigProvider(runner, "zig");

        zig.Link(new LinkRequest(["a.o"], "a", "x86_64-linux-gnu", OptimizeMode.Debug, ["c", "m", "z"]));

        Assert.Equal(["cc", "-target", "x86_64-linux-gnu", "a.o", "-o", "a", "-lm", "-lz"], runner.Calls[0].Arguments);
    }

    [Fact]
    public void SelectionPrefersClangForTheHost()
    {
        var runner = new FakeProcessRunner((exe, _) => Ok(exe == "zig" ? "0.16.0" : "clang version 18.1.3"));
        var bag = new DiagnosticBag();

        IToolchainProvider? provider = ToolchainSelector.Select("auto", "x86_64-linux-gnu", true, runner, _ => null, name => name, bag);

        Assert.Equal("clang", provider!.Name);
        Assert.False(bag.HasError);
    }

    [Fact]
    public void SelectionFallsBackToZigWhenClangIsTooOld()
    {
        var runner = new FakeProcessRunner((exe, _) => Ok(exe == "zig" ? "0.16.0" : "clang version 17.0.1"));
        var bag = new DiagnosticBag();

        IToolchainProvider? provider = ToolchainSelector.Select("auto", "x86_64-linux-gnu", true, runner, _ => null, name => name, bag);

        Assert.Equal("zig", provider!.Name);
    }

    [Fact]
    public void SelectionReportsCD0002WhenNothingFits()
    {
        var runner = new FakeProcessRunner((_, _) => Ok("0.1.0"));
        var bag = new DiagnosticBag();

        IToolchainProvider? provider = ToolchainSelector.Select("auto", "x86_64-linux-gnu", true, runner, _ => null, name => name, bag);

        Assert.Null(provider);
        Assert.Contains(bag.Items, d => d.Code == DiagnosticCode.CD0002);
    }

    [Fact]
    public void EnvironmentVariableOverridesThePath()
    {
        var runner = new FakeProcessRunner((_, _) => Ok("0.16.0"));
        var bag = new DiagnosticBag();

        IToolchainProvider? provider = ToolchainSelector.Select(
            "zig",
            "x86_64-linux-gnu",
            true,
            runner,
            name => name == "CDELTA_ZIG" ? "/opt/zig" : null,
            name => name,
            bag);

        Assert.Equal("/opt/zig", provider!.Executable);
    }

    [Theory]
    [InlineData(null, "zig")]
    [InlineData("/opt/sysroot", "zig")]
    public void SelectionPrefersZigForAForeignTarget(string? sysroot, string expected)
    {
        var runner = new FakeProcessRunner((exe, _) => Ok(exe == "zig" ? "0.16.0" : "clang version 18.1.3"));
        var bag = new DiagnosticBag();

        IToolchainProvider? provider = ToolchainSelector.Select(
            "auto", "aarch64-linux-gnu", false, runner, name => name == "CDELTA_SYSROOT_AARCH64_LINUX_GNU" ? sysroot : null, name => name, bag);

        Assert.Equal(expected, provider!.Name);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("/opt/sysroot", true)]
    public void SelectionUsesClangForAForeignTargetOnlyWithASysroot(string? sysroot, bool found)
    {
        var runner = new FakeProcessRunner((_, _) => Ok("clang version 18.1.3"));
        var bag = new DiagnosticBag();

        IToolchainProvider? provider = ToolchainSelector.Select(
            "auto", "aarch64-linux-gnu", false, runner, name => name == "CDELTA_SYSROOT_AARCH64_LINUX_GNU" ? sysroot : null, name => name == "clang" ? name : null, bag);

        Assert.Equal(found, provider is not null);
    }

    [Fact]
    public void SelectionRefusesClangForAForeignTargetWithoutASysroot()
    {
        var runner = new FakeProcessRunner((_, _) => Ok("clang version 18.1.3"));
        var bag = new DiagnosticBag();

        IToolchainProvider? provider = ToolchainSelector.Select("clang", "aarch64-linux-gnu", false, runner, _ => null, name => name, bag);

        Assert.Null(provider);
        Assert.Contains(bag.Items, d => d.Code == DiagnosticCode.CD0002);
    }

    [Theory]
    [InlineData("13.3.0", true)]
    [InlineData("14.2.1", true)]
    [InlineData("12.4.0", false)]
    public void GccMinimumVersion(string reported, bool accepted)
    {
        var gcc = new GccProvider(new FakeProcessRunner((_, _) => Ok(reported + "\n")), "gcc");

        Assert.Equal(accepted, gcc.MeetsMinimumVersion(out string version));
        Assert.Equal(reported, version);
    }

    [Fact]
    public void GccCompilesForTheHostWithoutATargetFlag()
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var gcc = new GccProvider(runner, "gcc");

        gcc.Compile(new CompileRequest("a.c", "a.o", "x86_64-linux-gnu", OptimizeMode.ReleaseFast, ["inc"], ["X=1"]));

        Assert.Equal(
            ["-c", "-std=c11", "-fno-strict-aliasing", "-ffp-contract=off", "-w", "-O3", "-Iinc", "-DX=1", "a.c", "-o", "a.o"],
            runner.Calls[0].Arguments);
    }

    [Theory]
    [InlineData("gcc", "g++")]
    [InlineData("/usr/bin/gcc-13", "/usr/bin/g++-13")]
    public void GccUsesItsCppDriverForCpp(string executable, string expected)
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var gcc = new GccProvider(runner, executable);

        gcc.Compile(new CompileRequest("a.cpp", "a.o", "x86_64-linux-gnu", OptimizeMode.Debug, [], [], null, true));
        gcc.Link(new LinkRequest(["a.o"], "a", "x86_64-linux-gnu", OptimizeMode.Debug, [], null, null, true));

        Assert.Equal(expected, runner.Calls[0].Executable);
        Assert.Equal(expected, runner.Calls[1].Executable);
    }

    [Fact]
    public void GccLinksSharedLibraries()
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var gcc = new GccProvider(runner, "gcc");

        gcc.Link(new LinkRequest(["a.o"], "liba.so", "x86_64-linux-gnu", OptimizeMode.Debug, ["c", "m"], Shared: true));

        Assert.Equal(["-shared", "a.o", "-o", "liba.so", "-lm"], runner.Calls[0].Arguments);
    }

    [Fact]
    public void GccArchivesWithAr()
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var gcc = new GccProvider(runner, "gcc");

        gcc.Archive(new ArchiveRequest(["a.o"], "liba.a", "x86_64-linux-gnu"));

        Assert.Equal(["rcs", "liba.a", "a.o"], runner.Calls[0].Arguments);
    }

    [Fact]
    public void GccProbesItsIncludeDirectoriesWithoutATarget()
    {
        var runner = new FakeProcessRunner((_, _) => new ToolResult(0, string.Empty, "#include <...> search starts here:\n /usr/include\nEnd of search list.\n", string.Empty));
        var gcc = new GccProvider(runner, "gcc");

        Assert.Equal(["/usr/include"], gcc.SystemIncludeDirectories("x86_64-linux-gnu"));
        Assert.Equal(["-E", "-x", "c", "-v"], runner.Calls[0].Arguments.Take(4));
    }

    [Fact]
    public void ExplicitGccIsFoundByItsVariableOrPath()
    {
        var runner = new FakeProcessRunner((_, _) => Ok("13.3.0"));
        var bag = new DiagnosticBag();

        IToolchainProvider? provider = ToolchainSelector.Select("gcc", "x86_64-linux-gnu", true, runner, name => name == "CDELTA_GCC" ? "/opt/gcc" : null, name => name, bag);

        Assert.Equal("gcc", provider!.Name);
        Assert.Equal("/opt/gcc", provider.Executable);
    }

    [Fact]
    public void GccIsNotUsedForOtherTargets()
    {
        var runner = new FakeProcessRunner((_, _) => Ok("13.3.0"));
        var bag = new DiagnosticBag();

        Assert.Null(ToolchainSelector.Select("gcc", "aarch64-linux-gnu", false, runner, _ => null, name => name, bag));
        Assert.Contains(bag.Items, d => d.Code == DiagnosticCode.CD0002);
    }

    [Fact]
    public void GccTooOldIsCD0002()
    {
        var runner = new FakeProcessRunner((_, _) => Ok("12.3.0"));
        var bag = new DiagnosticBag();

        Assert.Null(ToolchainSelector.Select("gcc", "x86_64-linux-gnu", true, runner, _ => null, name => name, bag));
        Assert.Contains(bag.Items, d => d.Code == DiagnosticCode.CD0002);
    }

    [Fact]
    public void AutoOnALinuxHostTriesClangThenGccThenZig()
    {
        var runner = new FakeProcessRunner((exe, _) => Ok(exe == "gcc" ? "13.3.0" : exe == "zig" ? "0.16.0" : "clang version 17.0.1"));
        var bag = new DiagnosticBag();

        Assert.Equal("gcc", ToolchainSelector.Select("auto", "x86_64-linux-gnu", true, runner, _ => null, name => name, bag)!.Name);
    }

    [Theory]
    [InlineData(".{\n    .lib_dir = \"/opt/zig/lib\",\n}")]
    [InlineData("{\n \"lib_dir\": \"/opt/zig/lib\"\n}")]
    public void ZigBuiltinHeadersAreInTheLibraryDirectory(string environment)
    {
        var zig = new ZigProvider(new FakeProcessRunner((_, _) => Ok(environment)), "zig");

        Assert.Equal([Path.Combine("/opt/zig/lib", "include")], zig.BuiltinIncludeDirectories("x86_64-linux-gnu"));
    }

    [Fact]
    public void ClangBuiltinHeadersAreInTheResourceDirectory()
    {
        var runner = new FakeProcessRunner((_, _) => Ok("/opt/clang/lib/clang/18\n"));
        var clang = new ClangProvider(runner, "clang");

        Assert.Equal([Path.Combine("/opt/clang/lib/clang/18", "include")], clang.BuiltinIncludeDirectories("x86_64-linux-gnu"));
        Assert.Equal(["-print-resource-dir"], runner.Calls[0].Arguments);
    }

    [Fact]
    public void GccBuiltinHeadersSkipADirectoryItDoesNotHave()
    {
        var runner = new FakeProcessRunner((_, _) => Ok(string.Empty));
        var gcc = new GccProvider(runner, "gcc");

        Assert.Empty(gcc.BuiltinIncludeDirectories("x86_64-linux-gnu"));
        Assert.Equal(["-print-file-name=include", "-print-file-name=include-fixed"], runner.Calls.Select(call => call.Arguments[0]));
    }
}
