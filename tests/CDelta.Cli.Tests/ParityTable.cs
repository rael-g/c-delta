using System.Text.RegularExpressions;
using CDelta.Tests;

namespace CDelta.Cli.Tests;

internal sealed record ParityRow(string Dotnet, string Cdc, string Kind)
{
    private const string CommandsHeading = "## Commands";
    private const string SamePlaceholder = "<same>";
    private const string TemplatePlaceholder = "<other template>";
    private const string SamplePlaceholder = "sample";
    private const string CdcPrefix = "cdc ";
    private const string DotnetPrefix = "dotnet ";
    private const int CellCount = 4;

    public static IReadOnlyList<ParityRow> Read(string? text = null)
    {
        string document = text ?? File.ReadAllText(Path.Combine(GoldenFile.RepositoryRoot(), "docs", "compiler", "dotnet-parity.md"));
        string commands = document[document.IndexOf(CommandsHeading, StringComparison.Ordinal)..];
        commands = commands[..commands.IndexOf("\n## ", CommandsHeading.Length, StringComparison.Ordinal)];
        var rows = new List<ParityRow>();
        foreach (string line in commands.Split('\n').Where(line => line.StartsWith('|') && !Regex.IsMatch(line, @"^\|[-| ]+\|$")).Skip(1))
        {
            string[] cells = line.Trim().Trim('|').Split('|').Select(cell => cell.Trim()).ToArray();
            Assert.Equal(CellCount, cells.Length);
            rows.Add(new ParityRow(cells[0], cells[1], cells[2]));
        }

        return rows;
    }

    public IEnumerable<string[]> Probes() => Kind == "refused" ? RefusedProbes() : CdcProbes();

    private IEnumerable<string[]> RefusedProbes()
    {
        foreach (string item in Items(Dotnet))
        {
            string command = item.StartsWith(DotnetPrefix, StringComparison.Ordinal) ? item[DotnetPrefix.Length..] : item;
            yield return command.Replace(TemplatePlaceholder, SamplePlaceholder).Split(' ');
        }
    }

    private IEnumerable<string[]> CdcProbes()
    {
        var names = Items(Dotnet).Select(item => item.Split(' ')[^1]).ToList();
        string[] resolved = [];
        string previous = string.Empty;
        foreach (string item in Items(Cdc))
        {
            string full = item.StartsWith(CdcPrefix, StringComparison.Ordinal) ? item : previous[..(previous.LastIndexOf(' ') + 1)] + item;
            previous = full;
            string command = Regex.Replace(full[CdcPrefix.Length..], @" \[[^\]]*\]", string.Empty)
                .Replace("<file.csz>", "a.csz").Replace("<command>", "build");
            if (command.Contains(SamePlaceholder, StringComparison.Ordinal))
            {
                resolved = [.. names.Select(name => command.Replace(SamePlaceholder, name))];
                foreach (string expansion in resolved)
                {
                    yield return expansion.Split(' ');
                }
            }
            else
            {
                yield return command.Split(' ');
            }
        }
    }

    private static IEnumerable<string> Items(string cell) => Regex.Matches(cell, "`([^`]*)`").Select(match => match.Groups[1].Value);
}
