using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class CapturingEscapeRule : SubsetRule
{
    private const int MaxDepth = 8;

    public override DiagnosticCode Code => DiagnosticCode.CD2002;

    public override void Register(AnalysisContext context)
    {
        context.RegisterOperationAction(
            operation =>
            {
                var returned = (IReturnOperation)operation.Operation;
                if (returned.ReturnedValue is not null && IsCapturing(operation.Compilation, returned.ReturnedValue, 0))
                {
                    Report(operation, returned);
                }
            },
            OperationKind.Return);
        context.RegisterOperationAction(
            operation =>
            {
                var assignment = (ISimpleAssignmentOperation)operation.Operation;
                if (LeavesFrame(assignment.Target) && IsCapturing(operation.Compilation, assignment.Value, 0)
                    || StoredBy(assignment.Target) is { } stored && IsCapturing(operation.Compilation, assignment.Value, 0, CapturesNothing(stored)))
                {
                    Report(operation, assignment);
                }
            },
            OperationKind.SimpleAssignment);
        context.RegisterOperationAction(
            operation =>
            {
                var argument = (IArgumentOperation)operation.Operation;
                if (argument.Parameter is { } parameter && IsStored(parameter) && IsCapturing(operation.Compilation, argument.Value, 0))
                {
                    Report(operation, argument);
                }
            },
            OperationKind.Argument);
        context.RegisterOperationAction(
            operation =>
            {
                var subscription = (IEventAssignmentOperation)operation.Operation;
                if (subscription.Adds && IsCapturing(operation.Compilation, subscription.HandlerValue, 0))
                {
                    Report(operation, subscription);
                }
            },
            OperationKind.EventAssignment);
    }

    internal static bool IsStored(IParameterSymbol parameter) =>
        parameter.GetAttributes().Any(attribute => attribute.AttributeClass is { Name: "StoredAttribute", ContainingNamespace.Name: "CDelta" });

    private static AttributeData? StoredBy(IOperation target) =>
        target is IPropertyReferenceOperation { Property: { } property }
            ? property.OriginalDefinition.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass is { Name: "StoredAttribute", ContainingNamespace.Name: "CDelta" })
            : null;

    private static bool CapturesNothing(AttributeData stored) =>
        stored.NamedArguments.Any(argument => argument.Key == "CapturesNothing" && argument.Value.Value is true);

    private static bool LeavesFrame(IOperation target)
    {
        switch (target)
        {
            case IFieldReferenceOperation { Field.IsStatic: true }:
                return true;
            case IFieldReferenceOperation { Instance: { } instance }:
                return LeavesFrame(instance);
            case IEventReferenceOperation { Event.IsStatic: true }:
                return true;
            case IEventReferenceOperation { Instance: { } subscribed }:
                return LeavesFrame(subscribed);
            case IParameterReferenceOperation parameter:
                return parameter.Parameter.RefKind is RefKind.Ref or RefKind.Out;
            case IArrayElementReferenceOperation element:
                return LeavesFrame(element.ArrayReference);
            case IPropertyReferenceOperation { Instance: { } owner, Property: { } property } when IsAutomatic(property):
                return LeavesFrame(owner);
            case IInvocationOperation or IPropertyReferenceOperation:
                return true;
            case IConversionOperation conversion:
                return LeavesFrame(conversion.Operand);
            default:
                return target.Syntax is PrefixUnaryExpressionSyntax { OperatorToken.Text: "*" };
        }
    }

    private static bool IsAutomatic(IPropertySymbol property) =>
        property.ContainingType.GetMembers().OfType<IFieldSymbol>().Any(field => SymbolEqualityComparer.Default.Equals(field.AssociatedSymbol, property))
        && property.SetMethod?.DeclaringSyntaxReferences.All(reference => reference.GetSyntax() is AccessorDeclarationSyntax { Body: null, ExpressionBody: null }) != false;

    private static bool IsCapturing(Compilation compilation, IOperation operation, int depth, bool strict = false)
    {
        if (depth > MaxDepth)
        {
            return false;
        }

        switch (operation)
        {
            case IConversionOperation conversion:
                return IsCapturing(compilation, conversion.Operand, depth + 1, strict);
            case IParenthesizedOperation parenthesized:
                return IsCapturing(compilation, parenthesized.Operand, depth + 1, strict);
            case IDelegateCreationOperation creation:
                return IsCapturing(compilation, creation.Target, depth + 1, strict);
            case IAnonymousFunctionOperation lambda:
                return Captures(operation.SemanticModel, lambda.Syntax, strict);
            case IMethodReferenceOperation { Method.MethodKind: MethodKind.LocalFunction } reference:
                return reference.Method.DeclaringSyntaxReferences.Any(r => Captures(operation.SemanticModel, r.GetSyntax(), strict));
            case ILocalReferenceOperation local:
                return LocalInitializer(compilation, local.Local) is { } initializer && IsCapturing(compilation, initializer, depth + 1, strict);
            case IObjectCreationOperation creation:
                return HoldsDelegate(creation.Type, 0) && creation.Arguments.Any(a => IsCapturing(compilation, a.Value, depth + 1, strict));
            case IInvocationOperation invocation:
                return HoldsDelegate(invocation.Type, 0)
                    && (invocation.Arguments.Any(a => IsCapturing(compilation, a.Value, depth + 1, strict))
                        || invocation.Instance is { } instance && IsCapturing(compilation, instance, depth + 1, strict));
            default:
                return false;
        }
    }

    private static bool Captures(SemanticModel? model, SyntaxNode function, bool strict)
    {
        if (model is null || function.Parent is null)
        {
            return false;
        }

        return HandleCaptures.Of(model, function).Count > 0 && (strict || HandleCaptures.Held(model, function) is null);
    }

    private static bool HoldsDelegate(ITypeSymbol? type, int depth)
    {
        if (type is null || depth > MaxDepth)
        {
            return false;
        }

        if (type.TypeKind == TypeKind.Delegate)
        {
            return true;
        }

        return type.TypeKind == TypeKind.Struct
            && type.GetMembers().Any(member =>
                member is IFieldSymbol { IsStatic: false } field && HoldsDelegate(field.Type, depth + 1)
                || member is IEventSymbol { IsStatic: false });
    }

    private static IOperation? LocalInitializer(Compilation compilation, ILocalSymbol local)
    {
        foreach (SyntaxReference reference in local.DeclaringSyntaxReferences)
        {
            if (reference.GetSyntax() is VariableDeclaratorSyntax { Initializer: { } initializer })
            {
                return compilation.GetSemanticModel(initializer.SyntaxTree).GetOperation(initializer.Value);
            }
        }

        return null;
    }
}
