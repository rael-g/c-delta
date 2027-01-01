using GeneratedFiles = CDelta.Diagnostics.GeneratedFiles;
using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using System.Collections.Concurrent;

namespace CDelta.Frontend.CSharp.Rules.Checks;

internal sealed class CInteropRule : SubsetRule
{
    private const string ExportAttributeName = "CDelta.ExportAttribute";
    private const string WeakAttributeName = "CDelta.WeakAttribute";
    private const string SectionAttributeName = "CDelta.SectionAttribute";
    private const string ImportAttributeName = "CDelta.ImportAttribute";
    private const string OpaqueAttributeName = "CDelta.OpaqueAttribute";
    private const string ThreadStaticAttributeName = "System.ThreadStaticAttribute";

    private static readonly string[] _rejectedDllImportOptions = ["CharSet", "SetLastError", "BestFitMapping", "ThrowOnUnmappableChar"];

    public override DiagnosticCode Code => DiagnosticCode.CD6002;

    public override void Register(AnalysisContext context)
    {
        context.RegisterCompilationStartAction(compilation =>
        {
            var names = new ConcurrentDictionary<string, ConcurrentBag<ExportSite>>();
            compilation.RegisterSyntaxNodeAction(node => CollectExport(node, names), SyntaxKind.MethodDeclaration);
            compilation.RegisterSymbolAction(symbol => CollectExportedDeclaration(symbol, names), SymbolKind.NamedType, SymbolKind.Field);
            compilation.RegisterCompilationEndAction(end =>
            {
                foreach (ConcurrentBag<ExportSite> sites in names.Values)
                {
                    ExportSite[] written = [.. sites];
                    ExportSite[] ordered = [.. (written.Any(site => IsBridge(site.Place)) ? written.Where(site => IsBridge(site.Place)) : written).OrderBy(site => site.Place.SourceTree?.FilePath, StringComparer.Ordinal).ThenBy(site => site.Place.SourceSpan.Start)];
                    foreach (ExportSite site in ordered.Skip(1).Where(site => !IsWeakPair(ordered[0], site, ordered.Length)))
                    {
                        end.ReportDiagnostic(Create(DiagnosticCode.CD6005, site.Place));
                    }
                }
            });
        });
        context.RegisterSymbolAction(CheckWeakAndSection, SymbolKind.Method, SymbolKind.Field);
        context.RegisterSyntaxNodeAction(CheckImportClass, SyntaxKind.ClassDeclaration);
        context.RegisterSyntaxNodeAction(CheckMethod, SyntaxKind.MethodDeclaration);
        context.RegisterOperationAction(CheckUse, OperationKind.Invocation, OperationKind.FieldReference);
        context.RegisterOperationAction(CheckMacroAddress, OperationKind.AddressOf, OperationKind.Argument);
    }

    private void CheckImportClass(SyntaxNodeAnalysisContext context)
    {
        var declaration = (ClassDeclarationSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(declaration) is not { } symbol || !Syntax.HasAttribute(symbol, "CDelta.ImportAttribute"))
        {
            return;
        }

        if (!Syntax.Has(declaration, SyntaxKind.StaticKeyword) || !Syntax.Has(declaration, SyntaxKind.PartialKeyword))
        {
            context.ReportDiagnostic(Create(DiagnosticCode.CD6002, declaration.Identifier.GetLocation()));
        }
    }

    private void CheckMethod(SyntaxNodeAnalysisContext context)
    {
        var declaration = (MethodDeclarationSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(declaration) is not { } method)
        {
            return;
        }

        CheckExport(context, declaration, method);
        CheckMacroTemplate(context, declaration, method);
        CheckInterrupt(context, declaration, method);
        if (Syntax.HasAttribute(method, "CDelta.CMacroAttribute") && !(method.IsStatic && method.IsExtern))
        {
            context.ReportDiagnostic(Create(DiagnosticCode.CD6008, declaration.Identifier.GetLocation()));
        }

        foreach (AttributeSyntax attribute in declaration.AttributeLists.SelectMany(l => l.Attributes))
        {
            if (!IsDllImport(attribute))
            {
                continue;
            }

            foreach (AttributeArgumentSyntax argument in attribute.ArgumentList?.Arguments ?? [])
            {
                string? name = argument.NameEquals?.Name.Identifier.ValueText;
                bool rejected = name is not null && _rejectedDllImportOptions.Contains(name)
                    || name == "PreserveSig" && argument.Expression.IsKind(SyntaxKind.FalseLiteralExpression);
                if (rejected)
                {
                    context.ReportDiagnostic(Create(DiagnosticCode.CD6007, argument.GetLocation()));
                }
            }
        }
    }

    private static bool IsDllImport(AttributeSyntax attribute) =>
        attribute.Name.ToString() is "DllImport" or "DllImportAttribute" or "System.Runtime.InteropServices.DllImport";

    private void CheckUse(OperationAnalysisContext context)
    {
        ISymbol? used = context.Operation switch
        {
            IInvocationOperation invocation => invocation.TargetMethod,
            IFieldReferenceOperation field => field.Field,
            _ => null,
        };
        if (used is not null && Syntax.HasAttribute(used, "CDelta.UnsupportedAttribute"))
        {
            context.ReportDiagnostic(Create(DiagnosticCode.CD6003, context.Operation.Syntax.GetLocation()));
        }
    }

    private static void CheckInterrupt(SyntaxNodeAnalysisContext context, MethodDeclarationSyntax declaration, IMethodSymbol method)
    {
        bool handler = method.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == "CDelta.InterruptAttribute");
        if (handler && !(method.IsStatic && method.ReturnsVoid && method.Parameters.Length == 0))
        {
            context.ReportDiagnostic(Create(DiagnosticCode.CD6013, declaration.Identifier.GetLocation()));
        }
    }

    private static void CheckMacroTemplate(SyntaxNodeAnalysisContext context, MethodDeclarationSyntax declaration, IMethodSymbol method)
    {
        AttributeData? macro = method.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == "CDelta.CMacroAttribute");
        if (macro is null || macro.ConstructorArguments.Length != 1 || macro.ConstructorArguments[0].Value is not string template)
        {
            return;
        }

        foreach (string placeholder in Placeholders(template))
        {
            bool known = int.TryParse(placeholder, out int index)
                ? index >= 0 && index < method.Parameters.Length
                : method.TypeParameters.Any(parameter => parameter.Name == placeholder);
            if (!known)
            {
                context.ReportDiagnostic(Create(DiagnosticCode.CD6011, declaration.Identifier.GetLocation()));
                return;
            }
        }
    }

    private static IEnumerable<string> Placeholders(string template)
    {
        int i = 0;
        while (i < template.Length)
        {
            int close = template[i] == '{' ? template.IndexOf('}', i) : -1;
            if (close < 0)
            {
                i++;
                continue;
            }

            yield return template.Substring(i + 1, close - i - 1);
            i = close + 1;
        }
    }

    private static void CheckMacroAddress(OperationAnalysisContext context)
    {
        IOperation? operand = context.Operation switch
        {
            IAddressOfOperation address => address.Reference,
            IArgumentOperation { Parameter.RefKind: RefKind.Ref or RefKind.Out or RefKind.In or RefKind.RefReadOnlyParameter } argument => argument.Value,
            _ => null,
        };
        if (operand is IFieldReferenceOperation field && field.Field.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == "CDelta.CMacroAttribute"))
        {
            context.ReportDiagnostic(Create(DiagnosticCode.CD6012, operand.Syntax.GetLocation()));
        }
    }

    private static bool IsWeakPair(ExportSite first, ExportSite second, int count) =>
        count == 2 && first.Weak != second.Weak && first.Signature == second.Signature;

    private static void CheckWeakAndSection(SymbolAnalysisContext context)
    {
        ISymbol symbol = context.Symbol;
        if (IsWeak(symbol) && ExportOf(symbol) is null)
        {
            context.ReportDiagnostic(Create(DiagnosticCode.CD6015, symbol.Locations[0]));
        }

        if (symbol is IFieldSymbol field && HasAttribute(field, SectionAttributeName) && HasAttribute(field, ThreadStaticAttributeName))
        {
            context.ReportDiagnostic(Create(DiagnosticCode.CD6016, symbol.Locations[0]));
        }
    }

    private static bool HasAttribute(ISymbol symbol, string name) =>
        symbol.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == name);

    private static bool IsWeak(ISymbol symbol) => HasAttribute(symbol, WeakAttributeName);

    private static string SignatureOf(ISymbol symbol) => symbol switch
    {
        IMethodSymbol method => method.ReturnType.ToDisplayString() + "(" + string.Join(",", method.Parameters.Select(parameter => parameter.Type.ToDisplayString())) + ")",
        IFieldSymbol field => field.Type.ToDisplayString(),
        _ => symbol.Name,
    };

    private sealed class ExportSite(Location place, bool weak, string signature)
    {
        public Location Place { get; } = place;

        public bool Weak { get; } = weak;

        public string Signature { get; } = signature;
    }

    private static AttributeData? ExportOf(ISymbol symbol) =>
        symbol.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == ExportAttributeName);

    private static void CollectExport(SyntaxNodeAnalysisContext context, ConcurrentDictionary<string, ConcurrentBag<ExportSite>> names)
    {
        var declaration = (MethodDeclarationSyntax)context.Node;
        if (context.SemanticModel.GetDeclaredSymbol(declaration) is not { } method || ExportOf(method) is not { } export)
        {
            return;
        }

        string name = ExportName(method);
        names.GetOrAdd(name, _ => []).Add(new ExportSite(declaration.Identifier.GetLocation(), IsWeak(method), SignatureOf(method)));
    }

    private static string ExportName(IMethodSymbol method) =>
        ExportOf(method) is { ConstructorArguments.Length: 1 } export && export.ConstructorArguments[0].Value is string given ? given : method.Name;

    private static bool IsBridge(Location place) =>
        place.SourceTree?.FilePath.EndsWith(GeneratedFiles.ExportsSuffix, StringComparison.Ordinal) ?? false;

    private static bool ImplementsImport(INamespaceOrTypeSymbol scope, string name) =>
        scope.GetMembers().OfType<INamespaceOrTypeSymbol>().Any(member => ImplementsImport(member, name))
        || scope is INamedTypeSymbol type && Syntax.HasAttribute(type, "CDelta.ImportAttribute")
            && type.GetMembers().OfType<IMethodSymbol>().Any(method => CNameOf(method) == name);

    private static string CNameOf(IMethodSymbol method) =>
        method.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == "CDelta.CNameAttribute") is { ConstructorArguments.Length: 1 } attributed
            && attributed.ConstructorArguments[0].Value is string given
            ? given
            : method.Name;

    private static void CollectExportedDeclaration(SymbolAnalysisContext context, ConcurrentDictionary<string, ConcurrentBag<ExportSite>> names)
    {
        ISymbol symbol = context.Symbol;
        if (symbol is INamedTypeSymbol { TypeKind: not (Microsoft.CodeAnalysis.TypeKind.Struct or Microsoft.CodeAnalysis.TypeKind.Enum) } || ExportOf(symbol) is not { } export)
        {
            return;
        }

        string name = export.ConstructorArguments.Length == 1 && export.ConstructorArguments[0].Value is string given ? given : symbol.Name;
        names.GetOrAdd(name, _ => []).Add(new ExportSite(symbol.Locations[0], IsWeak(symbol), SignatureOf(symbol)));
        if (symbol is IFieldSymbol field && !IsCType(field.Type))
        {
            context.ReportDiagnostic(Create(DiagnosticCode.CD6004, symbol.Locations[0]));
        }
    }

    private static void CheckExport(SyntaxNodeAnalysisContext context, MethodDeclarationSyntax declaration, IMethodSymbol method)
    {
        if (ExportOf(method) is null)
        {
            return;
        }

        if (method.IsGenericMethod || method.IsVararg)
        {
            context.ReportDiagnostic(Create(DiagnosticCode.CD6006, declaration.Identifier.GetLocation()));
            return;
        }

        if ((!IsCType(method.ReturnType) || method.Parameters.Any(parameter => !IsCType(parameter.Type)))
            && !ImplementsImport(context.Compilation.Assembly.GlobalNamespace, ExportName(method)))
        {
            context.ReportDiagnostic(Create(DiagnosticCode.CD6004, declaration.Identifier.GetLocation()));
        }
    }

    private static bool IsCType(ITypeSymbol type) => type switch
    {
        IPointerTypeSymbol pointer => IsCPointee(pointer.PointedAtType),
        IFunctionPointerTypeSymbol function => IsCType(function.Signature.ReturnType) && function.Signature.Parameters.All(parameter => IsCType(parameter.Type)),
        { SpecialType: SpecialType.System_Void or SpecialType.System_Boolean or SpecialType.System_SByte or SpecialType.System_Byte
            or SpecialType.System_Int16 or SpecialType.System_UInt16 or SpecialType.System_Int32 or SpecialType.System_UInt32
            or SpecialType.System_Int64 or SpecialType.System_UInt64 or SpecialType.System_Single or SpecialType.System_Double
            or SpecialType.System_IntPtr or SpecialType.System_UIntPtr } => true,
        INamedTypeSymbol { Name: "CLong" or "CULong", ContainingNamespace: { Name: "InteropServices" } } => true,
        INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct or Microsoft.CodeAnalysis.TypeKind.Enum } named => ExportOf(named) is not null || IsImportedRaw(named),
        _ => false,
    };

    private static bool IsCPointee(ITypeSymbol type) => type switch
    {
        IPointerTypeSymbol or IFunctionPointerTypeSymbol => IsCType(type),
        { SpecialType: SpecialType.System_String } => false,
        INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } => false,
        INamedTypeSymbol { Name: "Span" or "ReadOnlySpan", ContainingNamespace: { Name: "System" } } => false,
        INamedTypeSymbol { Name: "Result", ContainingNamespace: { Name: "CDelta" } } => false,
        _ => true,
    };

    private static bool IsImportedRaw(INamedTypeSymbol type)
    {
        if (HasAttribute(type, OpaqueAttributeName))
        {
            return false;
        }

        for (INamedTypeSymbol? owner = type.ContainingType; owner is not null; owner = owner.ContainingType)
        {
            if (HasAttribute(owner, ImportAttributeName))
            {
                return true;
            }
        }

        return false;
    }

    private static Microsoft.CodeAnalysis.Diagnostic Create(DiagnosticCode code, Location location) =>
        Microsoft.CodeAnalysis.Diagnostic.Create(Descriptors.For(code), location);
}
