using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CDelta.Toolchain;

namespace CDelta.Driver;

public sealed partial class StackResolver(IProcessRunner runner, Func<string, string?> find, IReadOnlyList<StackSymbols> builds)
{
    private const string Symbolizer = "llvm-symbolizer";
    private const string Unknown = "??";
    private const string NoSymbols = " note: not resolved: no symbols for build ";
    private const string NoDebugBundle = " note: not resolved: no dSYM for ";
    private const string DebugBundleExtension = ".dSYM";
    private const string NoSymbolizer = " note: not resolved: llvm-symbolizer not found";

    public static bool IsHeader(string line) => HeaderLine().IsMatch(line);

    public static bool IsFrame(string line) => FrameLine().IsMatch(line);

    public string Resolve(string header, IReadOnlyList<string> frames)
    {
        string identifier = HeaderLine().Match(header).Groups[1].Value;
        StackSymbols? symbols = builds.FirstOrDefault(build => build.Identifier == identifier);
        if (symbols is null)
        {
            return AsItCame(header, frames, NoSymbols + identifier);
        }

        string? symbolizer = find(Symbolizer);
        if (symbolizer is null)
        {
            return AsItCame(header, frames, NoSymbolizer);
        }

        if (ElfImage.Base(symbols.Binary) is null && MachImage.Base(symbols.Binary) is not null && !Directory.Exists(symbols.Binary + DebugBundleExtension))
        {
            return AsItCame(header, frames, NoDebugBundle + symbols.Binary);
        }

        StringBuilder text = new StringBuilder(header).Append('\n');
        var resolved = new List<(string Text, bool InProgram)>();
        foreach (string frame in frames)
        {
            resolved.Add(Resolved(symbolizer, symbols, frame));
        }

        int last = resolved.FindLastIndex(frame => frame.InProgram);
        for (int i = 0; i < resolved.Count; i++)
        {
            if (i <= last || last < 0)
            {
                text.Append(resolved[i].Text);
            }
        }

        return text.ToString();
    }

    private static string AsItCame(string header, IReadOnlyList<string> frames, string note) =>
        string.Concat(frames.Prepend(header).Append(note).Select(line => line + "\n"));

    private (string Text, bool InProgram) Resolved(string symbolizer, StackSymbols symbols, string frame)
    {
        var text = new StringBuilder();
        Match match = FrameLine().Match(frame);
        ulong returned = ulong.Parse(match.Groups[3].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var arguments = new List<string> { "--obj=" + symbols.Binary, "--inlining" };
        ulong call = returned == 0 ? 0 : returned - 1;
        if (match.Groups[2].Length > 0)
        {
            if ((ElfImage.Base(symbols.Binary) ?? MachImage.Base(symbols.Binary)) is { } start)
            {
                call += start;
            }
            else
            {
                arguments.Add("--relative-address");
            }
        }

        arguments.Add("0x" + call.ToString("x", CultureInfo.InvariantCulture));
        ToolResult result = runner.Run(symbolizer, arguments);
        string[] lines = result.StandardOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        bool inProgram = false;
        for (int i = 0; i + 1 < lines.Length; i += 2)
        {
            Match location = Location().Match(lines[i + 1]);
            if (!location.Success || location.Groups[1].Value == Unknown || !symbols.TryFind(lines[i], out bool hidden, out string name))
            {
                continue;
            }

            inProgram = true;
            if (!hidden)
            {
                text.Append(" #").Append(match.Groups[1].Value).Append(' ').Append(location.Groups[1].Value)
                    .Append(':').Append(location.Groups[2].Value).Append(" in ").Append(name).Append('\n');
            }
        }

        if (!inProgram)
        {
            text.Append(frame).Append('\n');
        }

        return (text.ToString(), inProgram);
    }

    [GeneratedRegex("^stack ([0-9a-f]{32}):$")]
    private static partial Regex HeaderLine();

    [GeneratedRegex("^  #([0-9]+) (\\+?)0x([0-9a-f]+)$")]
    private static partial Regex FrameLine();

    [GeneratedRegex("^(.*):([0-9]+):[0-9]+$")]
    private static partial Regex Location();
}
