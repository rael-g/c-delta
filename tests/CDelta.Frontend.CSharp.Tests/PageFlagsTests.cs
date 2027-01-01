using CDelta.Tests;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CDelta.Frontend.CSharp.Tests;

public sealed class PageFlagsTests
{
    private const int LinuxPrivateAnonymous = 0x02 | 0x20;
    private const int BsdPrivateAnonymous = 0x02 | 0x1000;

    [Theory]
    [InlineData("OS_LINUX", LinuxPrivateAnonymous)]
    [InlineData("OS_MACOS", BsdPrivateAnonymous)]
    [InlineData("OS_FREEBSD", BsdPrivateAnonymous)]
    public void PagesAreMappedPrivateAndAnonymous(string os, int flags)
    {
        string path = Path.Combine(GoldenFile.RepositoryRoot(), "lib", "std", "Heap.csz");
        SyntaxTree tree = CSharpSyntaxTree.ParseText(
            File.ReadAllText(path),
            new CSharpParseOptions(preprocessorSymbols: [os, "LINK_LIBC"]),
            cancellationToken: TestContext.Current.CancellationToken);
        VariableDeclaratorSyntax declarator = tree.GetRoot(TestContext.Current.CancellationToken)
            .DescendantNodes()
            .OfType<VariableDeclaratorSyntax>()
            .Single(variable => variable.Identifier.Text == "PrivateAnonymous");

        var field = (IFieldSymbol)CSharpCompilation.Create(
                "std",
                [tree],
                [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)])
            .GetSemanticModel(tree)
            .GetDeclaredSymbol(declarator, TestContext.Current.CancellationToken)!;

        Assert.Equal(flags, field.ConstantValue);
    }
}
