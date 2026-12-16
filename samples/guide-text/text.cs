using Std;

enum ScoreError { MissingSeparator, NotANumber }

static class Program
{
    static Result<int, ScoreError> Score(string line)
    {
        Span<string> fields = ["", ""];
        if (line.Split("=", fields) != 2)
        {
            return ScoreError.MissingSeparator;
        }

        if (!int.Parse(fields[1].Trim()).TryGet(out int points, out _))
        {
            return ScoreError.NotANumber;
        }

        return points;
    }

    static Result Main()
    {
        string table = "ana = 12\nbo = 30\n\ncy = 5\n";
        int total = 0;
        foreach (string line in table.EnumerateLines())
        {
            if (line == "")
            {
                continue;
            }

            total += Score(line).Try();
        }

        Console.WriteLine($"total {total}").Try();
        Console.WriteLine($"bad {Score("dee 7").IsError}").Try();
        return default;
    }
}
