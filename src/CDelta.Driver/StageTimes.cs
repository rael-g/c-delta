using System.Diagnostics;
using System.Globalization;

namespace CDelta.Driver;

internal enum Stage
{
    Load,
    Toolchain,
    Imports,
    Bind,
    Hooks,
    Core,
    Generate,
    Compile,
    Link,
}

internal sealed class StageTimes
{
    private const string TotalName = "total";

    private readonly TimeSpan[] _spent = new TimeSpan[Enum.GetValues<Stage>().Length];
    private long _began = Stopwatch.GetTimestamp();
    private TimeSpan _earlier;

    public void Restart(TimeSpan loaded)
    {
        Array.Clear(_spent);
        _spent[(int)Stage.Load] = loaded;
        _earlier = loaded;
        _began = Stopwatch.GetTimestamp();
    }

    public T Measure<T>(Stage stage, Func<T> work)
    {
        long began = Stopwatch.GetTimestamp();
        try
        {
            return work();
        }
        finally
        {
            _spent[(int)stage] += Stopwatch.GetElapsedTime(began);
        }
    }

    public IEnumerable<string> Lines() =>
        Enum.GetValues<Stage>()
            .Select(stage => Line(stage.ToString().ToLowerInvariant(), _spent[(int)stage]))
            .Append(Line(TotalName, _earlier + Stopwatch.GetElapsedTime(_began)));

    private static string Line(string name, TimeSpan spent) =>
        string.Create(CultureInfo.InvariantCulture, $"time: {name} {(long)spent.TotalMilliseconds} ms");
}
