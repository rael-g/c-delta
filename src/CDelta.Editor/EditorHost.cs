using System.Reflection;
using Microsoft.CodeAnalysis.Host.Mef;

namespace CDelta.Editor;

/// <summary>The Roslyn services every workspace of the program shares.</summary>
internal static class EditorHost
{
    private static readonly string[] _assemblies =
    [
        "Microsoft.CodeAnalysis.Workspaces",
        "Microsoft.CodeAnalysis.CSharp.Workspaces",
        "Microsoft.CodeAnalysis.Features",
        "Microsoft.CodeAnalysis.CSharp.Features",
    ];

    public static MefHostServices Services { get; } = MefHostServices.Create(_assemblies.Select(Assembly.Load));
}
