namespace CDelta.Frontend.CSharp;

public static class BuildSymbols
{
    public static IReadOnlyList<string> For(string target, string mode)
    {
        string[] parts = target.Split('-');
        string architecture = parts[0] switch
        {
            string thumb when thumb.StartsWith("thumb", StringComparison.Ordinal) => "ARM",
            string riscv when riscv.StartsWith("riscv32", StringComparison.Ordinal) => "RISCV32",
            string other => other.ToUpperInvariant(),
        };
        string os = parts[1] == "none" ? "freestanding" : parts[1];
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
        if (parts.Length > 2 && parts[2] is "gnu" or "musl" or "msvc")
        {
            symbols.Add("ABI_" + parts[2].ToUpperInvariant());
        }

        if (os != "freestanding")
        {
            symbols.Add("LINK_LIBC");
        }

        return symbols;
    }
}
