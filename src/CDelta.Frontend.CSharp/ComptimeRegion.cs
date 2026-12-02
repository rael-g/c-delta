using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FlowAnalysis;

namespace CDelta.Frontend.CSharp;

internal sealed record ComptimeRegion(IMethodSymbol Lambda, ControlFlowGraph Graph, IReadOnlyList<IParameterSymbol> Captures, IMethodSymbol Owner, string Key);
