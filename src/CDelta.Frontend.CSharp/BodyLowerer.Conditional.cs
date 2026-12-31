using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.FlowAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp;

internal sealed partial class BodyLowerer
{
    private const string ConditionalAttribute = "System.Diagnostics.ConditionalAttribute";

    private readonly Dictionary<ControlFlowGraph, HashSet<SyntaxNode>> _omittedCalls = [];
    private readonly Dictionary<ControlFlowGraph, HashSet<int>> _deadBlocks = [];

    private bool IsOmitted(IOperation? operation)
    {
        if (operation is null)
        {
            return false;
        }

        return IsWithin(operation, OmittedCallsOf(_cfg));
    }

    private HashSet<SyntaxNode> OmittedCallsOf(ControlFlowGraph cfg)
    {
        if (!_omittedCalls.TryGetValue(cfg, out HashSet<SyntaxNode>? omitted))
        {
            omitted = OmittedCalls(cfg);
            _omittedCalls[cfg] = omitted;
        }

        return omitted;
    }

    private static bool IsWithin(IOperation operation, HashSet<SyntaxNode> omitted)
    {
        IOperation expression = operation is IExpressionStatementOperation statement ? statement.Operation : operation;
        return omitted.Count > 0 && expression.Syntax.AncestorsAndSelf().Any(omitted.Contains);
    }

    private HashSet<int> DeadBlocks(ControlFlowGraph cfg)
    {
        if (!_deadBlocks.TryGetValue(cfg, out HashSet<int>? dead))
        {
            HashSet<SyntaxNode> omitted = OmittedCallsOf(cfg);
            dead = omitted.Count == 0 ? [] : [.. Reachable(cfg, []).Except(Reachable(cfg, omitted))];
            _deadBlocks[cfg] = dead;
        }

        return dead;
    }

    private static HashSet<int> Reachable(ControlFlowGraph cfg, HashSet<SyntaxNode> omitted)
    {
        var reached = new HashSet<int>();
        var pending = new Stack<BasicBlock>([cfg.Blocks[0]]);
        while (pending.TryPop(out BasicBlock? block))
        {
            if (!reached.Add(block.Ordinal))
            {
                continue;
            }

            bool branches = block.BranchValue is not null && !IsWithin(block.BranchValue, omitted);
            foreach (BasicBlock? next in new[] { block.FallThroughSuccessor?.Destination, branches ? block.ConditionalSuccessor?.Destination : null })
            {
                if (next is not null)
                {
                    pending.Push(next);
                }
            }
        }

        return reached;
    }

    private static HashSet<SyntaxNode> OmittedCalls(ControlFlowGraph cfg) =>
        cfg.Blocks
            .SelectMany(block => block.Operations.Concat(block.BranchValue is null ? [] : [block.BranchValue]))
            .SelectMany(root => root.DescendantsAndSelf())
            .OfType<IInvocationOperation>()
            .Where(IsCallRemoved)
            .Select(invocation => WholeCall(invocation.Syntax))
            .ToHashSet();

    private static bool IsCallRemoved(IInvocationOperation invocation)
    {
        IMethodSymbol method = invocation.TargetMethod;
        while (method.OverriddenMethod is { } overridden)
        {
            method = overridden;
        }

        var symbols = method.OriginalDefinition.GetAttributes()
            .Where(attribute => attribute.AttributeClass?.ToDisplayString() == ConditionalAttribute)
            .Select(attribute => attribute.ConstructorArguments.FirstOrDefault().Value as string)
            .ToList();
        return symbols.Count > 0
            && invocation.Syntax.SyntaxTree.Options is CSharpParseOptions options
            && !symbols.Any(symbol => options.PreprocessorSymbolNames.Contains(symbol));
    }

    private static SyntaxNode WholeCall(SyntaxNode call)
    {
        while (call.Parent is ConditionalAccessExpressionSyntax access)
        {
            call = access;
        }

        return call;
    }
}
