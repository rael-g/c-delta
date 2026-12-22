namespace CDelta.Driver.Tests;

public sealed class ProjectSchedulerTests
{
    private const int Pause = 50;
    private const int Limit = 3;
    private static readonly TimeSpan _patience = TimeSpan.FromSeconds(60);

    [Fact]
    public void IndependentProjectsRunTogetherUpToTheLimit()
    {
        int running = 0;
        int peak = 0;
        ScheduledProject[] projects = [.. Enumerable.Range(0, 2 * Limit).Select(index => new ScheduledProject("p" + index, []))];
        using var together = new Barrier(Limit);

        IReadOnlyDictionary<string, int> codes = ProjectScheduler.Run(projects, Limit, _ =>
        {
            int now = Interlocked.Increment(ref running);
            InterlockedMax(ref peak, now);
            bool met = together.SignalAndWait(_patience);
            Interlocked.Decrement(ref running);
            return met ? 0 : 1;
        });

        Assert.All(codes.Values, code => Assert.Equal(0, code));
        Assert.Equal(Limit, peak);
    }

    [Fact]
    public void AProjectWaitsForWhatItDependsOn()
    {
        var finished = new List<string>();
        var started = new List<string>();
        ScheduledProject[] projects = [new("app", ["lib"]), new("lib", [])];

        ProjectScheduler.Run(projects, 4, key =>
        {
            lock (finished)
            {
                started.Add(key);
            }

            Thread.Sleep(Pause);
            lock (finished)
            {
                finished.Add(key);
            }

            return 0;
        });

        Assert.Equal(["lib", "app"], started);
        Assert.Equal(["lib", "app"], finished);
    }

    [Fact]
    public void AFailureSkipsOnlyTheProjectsThatDependOnIt()
    {
        var ran = new List<string>();
        var skipped = new List<string>();
        ScheduledProject[] projects = [new("lib", []), new("app", ["lib"]), new("other", []), new("tool", ["app"])];

        IReadOnlyDictionary<string, int> codes = ProjectScheduler.Run(
            projects,
            4,
            key =>
            {
                lock (ran)
                {
                    ran.Add(key);
                }

                return key == "lib" ? 2 : 0;
            },
            (key, _) => skipped.Add(key));

        Assert.Equal(["app", "tool"], skipped.Order());
        Assert.Equal(["lib", "other"], ran.Order());
        Assert.Equal(2, codes["app"]);
        Assert.Equal(2, codes["tool"]);
        Assert.Equal(0, codes["other"]);
    }

    [Fact]
    public void ProjectsOfOneExclusiveGroupNeverRunTogether()
    {
        int running = 0;
        int peak = 0;
        ScheduledProject[] projects = [new("a", [], "prefix"), new("b", [], "prefix"), new("c", [])];

        ProjectScheduler.Run(projects, 4, key =>
        {
            if (key != "c")
            {
                InterlockedMax(ref peak, Interlocked.Increment(ref running));
                Thread.Sleep(Pause);
                Interlocked.Decrement(ref running);
            }

            return 0;
        });

        Assert.Equal(1, peak);
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int seen;
        do
        {
            seen = target;
        }
        while (value > seen && Interlocked.CompareExchange(ref target, value, seen) != seen);
    }
}
