using System.Reflection.PortableExecutable;
using CDelta.Tests;

namespace CDelta.Cli.Tests;

public sealed class PrecompiledAssembliesTests
{
    [Theory]
    [InlineData("Microsoft.CodeAnalysis.dll")]
    [InlineData("Microsoft.CodeAnalysis.CSharp.dll")]
    public void TheRoslynBesideALocallyBuiltCdcCarriesNativeCode(string name)
    {
        string configuration = new DirectoryInfo(AppContext.BaseDirectory).Name;
        using var image = new PEReader(File.OpenRead(Path.Combine(GoldenFile.RepositoryRoot(), "artifacts", "bin", "CDelta.Cli", configuration, name)));

        Assert.NotEqual(0, image.PEHeaders.CorHeader!.ManagedNativeHeaderDirectory.Size);
    }
}
