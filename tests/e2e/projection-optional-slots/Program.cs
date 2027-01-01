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

        Hooks hooks = default;
        hooks.Run = value => value + 1;
        int stepped = Api.Run(in hooks);
        hooks.Dispose();
        if (stepped != Driven)
        {
            return 3;
        }

        (Type, string)[] leftNull = [(typeof(JobsBase), "Tags"), (typeof(JobsBase), "Drain"), (typeof(JobsBase), "Label")];
        foreach ((Type type, string name) in leftNull)
        {
            MethodInfo method = type.GetMethod(name)!;
            if (method.IsAbstract || (method.IsVirtual && !method.IsFinal))
            {
                Console.Error.WriteLine(name + " can be overridden");
                return 2;
            }
        }

        return Success;
    }
}
