namespace CDelta.Toolchain;

internal static class CommonFlags
{
    private const string StripDebugAtLink = "-Wl,-S";
    private const string NoDebugInfo = "-g0";

    public static void AddCompileFlags(List<string> arguments, OptimizeMode mode, bool cStandard = true, bool framePointers = false)
    {
        if (framePointers)
        {
            arguments.Add("-fno-omit-frame-pointer");
            arguments.Add("-mno-omit-leaf-frame-pointer");
        }

        if (cStandard)
        {
            arguments.Add("-std=c11");
        }

        arguments.Add("-fno-strict-aliasing");
        arguments.Add("-ffp-contract=off");
        arguments.Add("-w");
        switch (mode)
        {
            case OptimizeMode.Debug:
                arguments.Add("-O0");
                arguments.Add("-g");
                break;
            case OptimizeMode.ReleaseSafe:
                arguments.Add("-O2");
                arguments.Add("-g");
                break;
            case OptimizeMode.ReleaseFast:
                arguments.Add("-O3");
                break;
            default:
                arguments.Add("-Os");
                break;
        }
    }

    public static void AddLinkerOptions(List<string> arguments, LinkRequest request)
    {
        if (request.NoStandardLibrary)
        {
            arguments.Add("-nostdlib");
        }

        if (request.Stripped)
        {
            arguments.Add(StripDebugAtLink);
        }

        if (request.EntrySymbol is { Length: > 0 } entry)
        {
            arguments.Add("-Wl,--entry=" + entry);
        }

        if (request.LinkerScript is { Length: > 0 } script)
        {
            arguments.Add("-T");
            arguments.Add(script);
        }

        foreach (string argument in request.LinkerArgs ?? [])
        {
            arguments.Add("-Wl," + argument);
        }
    }

    public static void AddSharedCompileFlags(List<string> arguments, CompileRequest request)
    {
        if (request.Dependencies is { } dependencies)
        {
            arguments.Add("-MD");
            arguments.Add("-MF");
            arguments.Add(dependencies);
        }

        if (request.Stripped)
        {
            arguments.Add(NoDebugInfo);
        }

        if (request.SharedLibrary || request.PositionIndependent)
        {
            arguments.Add("-fPIC");
        }

        if (request.SharedLibrary)
        {
            if (!request.ExportsEverything)
            {
                arguments.Add("-fvisibility=hidden");
            }
        }
    }

    private static string? Archive(string name, IReadOnlyList<string> directories) =>
        directories.Select(directory => Path.Combine(directory, "lib" + name + ".a")).FirstOrDefault(File.Exists);

    public static void AddLibraries(
        List<string> arguments,
        IReadOnlyList<string> libraries,
        IReadOnlyList<NativeLibrary> nativeLibraries,
        IReadOnlyList<string> directories,
        bool colonForm = true)
    {
        foreach (string directory in directories)
        {
            arguments.Add("-L" + directory);
        }

        foreach (NativeLibrary native in nativeLibraries)
        {
            if (native.Static && Archive(native.Name, directories) is { } archive)
            {
                arguments.Add(archive);
                continue;
            }

            if (native.Static && !colonForm)
            {
                arguments.AddRange(["-Wl,-Bstatic", "-l" + native.Name, "-Wl,-Bdynamic", "-Wl,-search_paths_first"]);
                continue;
            }

            arguments.Add(native.Static ? "-l:lib" + native.Name + ".a" : "-l" + native.Name);
        }

        foreach (string library in libraries)
        {
            if (library != "c")
            {
                arguments.Add("-l" + library);
            }
        }
    }
}
