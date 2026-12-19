using System.Runtime.ExceptionServices;

namespace CDelta.Driver;

public sealed record ScheduledProject(string Key, IReadOnlyList<string> DependsOn, string? Exclusive = null);

public static class ProjectScheduler
{
    private const int Failure = 1;

    public static IReadOnlyDictionary<string, int> Run(
        IReadOnlyList<ScheduledProject> projects,
        int parallelism,
        Func<string, int> work,
        Action<string, string>? skipped = null)
    {
        var keys = new HashSet<string>(projects.Select(project => project.Key), StringComparer.Ordinal);
        var codes = new Dictionary<string, int>(StringComparer.Ordinal);
        var started = new HashSet<string>(StringComparer.Ordinal);
        var occupied = new HashSet<string>(StringComparer.Ordinal);
        object gate = new();
        ExceptionDispatchInfo? thrown = null;
        int running = 0;

        lock (gate)
        {
            while (codes.Count < projects.Count)
            {
                bool settled = false;
                bool launched = false;
                foreach (ScheduledProject project in projects)
                {
                    if (started.Contains(project.Key))
                    {
                        continue;
                    }

                    List<string> needs = [.. project.DependsOn.Where(keys.Contains)];
                    if (needs.Any(need => !codes.ContainsKey(need)))
                    {
                        continue;
                    }

                    if (needs.FirstOrDefault(need => codes[need] != 0) is { } failed)
                    {
                        started.Add(project.Key);
                        codes[project.Key] = needs.Max(need => codes[need]);
                        skipped?.Invoke(project.Key, failed);
                        settled = true;
                        continue;
                    }

                    if (running >= Math.Max(1, parallelism) || (project.Exclusive is { } shared && occupied.Contains(shared)))
                    {
                        continue;
                    }

                    started.Add(project.Key);
                    launched = true;
                    running++;
                    if (project.Exclusive is { } claimed)
                    {
                        occupied.Add(claimed);
                    }

                    new Thread(() =>
                    {
                        int code;
                        try
                        {
                            code = work(project.Key);
                        }
                        catch (Exception exception)
                        {
                            code = Failure;
                            lock (gate)
                            {
                                thrown ??= ExceptionDispatchInfo.Capture(exception);
                            }
                        }

                        lock (gate)
                        {
                            codes[project.Key] = code;
                            running--;
                            if (project.Exclusive is { } released)
                            {
                                occupied.Remove(released);
                            }

                            Monitor.PulseAll(gate);
                        }
                    }).Start();
                }

                if (!settled && !launched && running == 0 && codes.Count < projects.Count)
                {
                    throw new InvalidOperationException("the projects depend on each other in a cycle");
                }

                if (!settled && codes.Count < projects.Count)
                {
                    Monitor.Wait(gate);
                }
            }
        }

        thrown?.Throw();
        return codes;
    }
}
