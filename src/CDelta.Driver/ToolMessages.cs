using System.Globalization;
using System.Text.RegularExpressions;
using CDelta.Diagnostics;

namespace CDelta.Driver;

internal static partial class ToolMessages
{
    [GeneratedRegex(@"^(?<path>.+?):(?<line>[0-9]+):(?<column>[0-9]+): (?<text>(?:fatal error|error|warning|note): .*)$")]
    private static partial Regex Located();

    [GeneratedRegex(@"^[0-9]+ (?:warnings?|errors?)(?: and [0-9]+ errors?)? generated\.$")]
    private static partial Regex Summary();

    public static Note[] Notes(string written)
    {
        var notes = new List<Note>();
        foreach (string line in written.ReplaceLineEndings("\n").Split('\n'))
        {
            Match match = Located().Match(line);
            if (match.Success)
            {
                var location = new Location(match.Groups["path"].Value, Number(match, "line"), Number(match, "column"));
                notes.Add(new Note(location, match.Groups["text"].Value));
            }
            else if (line.Length > 0 && !char.IsWhiteSpace(line[0]) && !Summary().IsMatch(line))
            {
                notes.Add(new Note(null, line.TrimEnd()));
            }
        }

        return [.. notes];
    }

    private static int Number(Match match, string group) => int.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);
}
