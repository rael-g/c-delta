using System.Globalization;

namespace CDelta.Conformance.Tests;

internal static class CaseTimes
{
    private const string Variable = "CDELTA_CASE_TIMES";

    private static readonly Lock _writing = new();

    public static void Record(TimeSpan elapsed, string name)
    {
        if (Environment.GetEnvironmentVariable(Variable) is not { Length: > 0 } path)
        {
            return;
        }

        lock (_writing)
        {
            File.AppendAllText(path, string.Create(CultureInfo.InvariantCulture, $"{elapsed.TotalSeconds:F1} {name}\n"));
        }
    }
}
