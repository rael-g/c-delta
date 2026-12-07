namespace CDelta.Toolchain;

public static class TargetTriples
{
    private static readonly (string Target, string Zig, string Clang)[] _table =
    [
        ("x86_64-linux-gnu", "x86_64-linux-gnu", "x86_64-unknown-linux-gnu"),
        ("x86_64-linux-musl", "x86_64-linux-musl", "x86_64-unknown-linux-musl"),
        ("aarch64-linux-gnu", "aarch64-linux-gnu", "aarch64-unknown-linux-gnu"),
        ("x86_64-windows-gnu", "x86_64-windows-gnu", "x86_64-w64-windows-gnu"),
        ("x86_64-windows-msvc", "x86_64-windows-msvc", "x86_64-pc-windows-msvc"),
        ("aarch64-macos-none", "aarch64-macos-none", "arm64-apple-macos"),
        ("wasm32-wasi-musl", "wasm32-wasi-musl", "wasm32-unknown-wasi"),
        ("x86_64-freestanding-none", "x86_64-freestanding-none", "x86_64-unknown-none-elf"),
        ("thumbv6m-none-eabi", "thumb-freestanding-eabi -mcpu=cortex_m0", "thumbv6m-none-eabi"),
        ("thumbv7em-none-eabi", "thumb-freestanding-eabi -mcpu=cortex_m4", "thumbv7em-none-eabi"),
        ("thumbv7em-none-eabihf", "thumb-freestanding-eabihf -mcpu=cortex_m4", "thumbv7em-none-eabihf"),
        ("riscv32imac-none-elf", "riscv32-freestanding-none -mcpu=generic_rv32+m+a+c", "riscv32-unknown-none-elf -march=rv32imac"),
    ];

    private const string GnuAbiSuffix = "-linux-gnu.";

    public static bool HasGlibcVersion(string target) => target.Contains(GnuAbiSuffix, StringComparison.Ordinal);

    public static string WithoutGlibcVersion(string target)
    {
        int at = target.IndexOf(GnuAbiSuffix, StringComparison.Ordinal);
        return at < 0 ? target : target[..(at + GnuAbiSuffix.Length - 1)];
    }

    public static string? Zig(string target)
    {
        foreach ((string Target, string Zig, string Clang) row in _table)
        {
            if (row.Target == target)
            {
                return row.Zig;
            }
        }

        return null;
    }

    public static string? Clang(string target)
    {
        foreach ((string Target, string Zig, string Clang) row in _table)
        {
            if (row.Target == target)
            {
                return row.Clang;
            }
        }

        return null;
    }

    public static string? ClangTriple(string target) => Clang(target)?.Split(' ')[0];

    public static IReadOnlyList<string> ZigArguments(string target) => Arguments(Zig(target)!, string.Empty);

    public static IReadOnlyList<string> ClangArguments(string target) => Arguments(Clang(target)!, "--target=");

    private static List<string> Arguments(string text, string triplePrefix)
    {
        string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var arguments = new List<string>();
        if (triplePrefix.Length == 0)
        {
            arguments.Add("-target");
        }

        arguments.Add(triplePrefix + parts[0]);
        arguments.AddRange(parts.Skip(1));
        return arguments;
    }
}
