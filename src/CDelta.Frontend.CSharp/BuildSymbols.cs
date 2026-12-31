namespace CDelta.Frontend.CSharp;

public static class BuildSymbols
{
    private const string Freestanding = "freestanding";

    public static bool IsFreestanding(string target) => OsOf(target.Split('-')) == Freestanding;

    private static string OsOf(string[] parts) => parts[1] == "none" ? Freestanding : parts[1];

    public static IReadOnlyList<string> For(string target, string mode, bool? linkLibC = null)
    {
        string[] parts = target.Split('-');
        string architecture = parts[0] switch
        {
            string thumb when thumb.StartsWith("thumb", StringComparison.Ordinal) => "ARM",
            string riscv when riscv.StartsWith("riscv32", StringComparison.Ordinal) => "RISCV32",
            string other => other.ToUpperInvariant(),
        };
        string os = OsOf(parts);
        var symbols = new List<string>
        {
            "ARCH_" + architecture,
            "OS_" + os.ToUpperInvariant(),
            "MODE_" + (mode switch
            {
                "ReleaseSafe" => "RELEASE_SAFE",
                "ReleaseFast" => "RELEASE_FAST",
                "ReleaseSmall" => "RELEASE_SMALL",
                _ => "DEBUG",
            }),
        };
        if (mode is not ("ReleaseSafe" or "ReleaseFast" or "ReleaseSmall"))
        {
            symbols.Add("DEBUG");
        }

        if (parts.Length > 2 && parts[2] is "gnu" or "musl" or "msvc")
        {
            symbols.Add("ABI_" + parts[2].ToUpperInvariant());
        }

        if (linkLibC ?? os != Freestanding)
        {
            symbols.Add("LINK_LIBC");
        }

        return symbols;
    }
}
