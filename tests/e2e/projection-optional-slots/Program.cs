using System;
using System.Reflection;
using Jobs;

sealed class Worker : JobsBase
{
    public int Calls;

    public override int Weigh(int value)
    {
        Calls++;
        return value * 2;
    }

    public override int Last(int value)
    {
        Calls++;
        return value + 1;
    }
}

static class Program
{
    private const int Success = 42;
    private const int Driven = 42;
    private const int DriveCalls = 2;

    static int Main()
    {
        using var worker = new Worker();
        if (Api.Drive(worker) != Driven || worker.Calls != DriveCalls)
        {
            return 1;
        }

        foreach (string name in new[] { "Each", "Tags", "Drain", "Label" })
        {
            MethodInfo method = typeof(JobsBase).GetMethod(name)!;
            if (method.IsAbstract || (method.IsVirtual && !method.IsFinal))
            {
                Console.Error.WriteLine(name + " can be overridden");
                return 2;
            }
        }

        return Success;
    }
}
