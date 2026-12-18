using CDelta.Toolchain;

namespace CDelta.Cli;

internal static class DapCommand
{
    public static int Run(IProcessRunner runner) =>
        new DebugAdapterServer(
            Console.OpenStandardInput(),
            Console.OpenStandardOutput(),
            new CdcDebugBuilder(runner),
            DebugAdapters.ForThisSystem(PathSearch.Find),
            NativeAdapterProcess.Start).Run();
}
