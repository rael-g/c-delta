using System.Globalization;
using System.Text.Json.Nodes;
using CDelta.Editor.Protocol;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace CDelta.Editor;

/// <summary>The lenses that run, test or debug the entry point and each test of a document.</summary>
internal static class CodeLensHandler
{
    private const string EntryPoint = "Main";
    private const string AttributeSuffix = "Attribute";
    private const string TestAttribute = "Test";
    private const string TheoryAttribute = "Theory";
    private const string CaseAttribute = "InlineData";
    private const string MemberAttribute = "MemberData";

    public static JsonArray Lenses(Document? document, JsonNode parameters)
    {
        var lenses = new JsonArray();
        if (document is null || parameters["workspace"]?.GetValue<string>() is not { Length: > 0 } project)
        {
            return lenses;
        }

        SourceText text = document.GetTextAsync().GetAwaiter().GetResult();
        SyntaxNode root = document.GetSyntaxRootAsync().GetAwaiter().GetResult()!;
        SemanticModel? model = document.GetSemanticModelAsync().GetAwaiter().GetResult();
        if (root.DescendantNodes(node => node is CompilationUnitSyntax).OfType<GlobalStatementSyntax>().FirstOrDefault() is { } first)
        {
            Add(lenses, text, first.Span, project, null, LensCommands.Run, LensCommands.Debug, LensCommands.RunTitle, LensCommands.DebugTitle);
        }

        foreach (MethodDeclarationSyntax method in root.DescendantNodes(node => node is not MethodDeclarationSyntax).OfType<MethodDeclarationSyntax>())
        {
            Method(lenses, text, model, method, project);
        }

        return lenses;
    }

    private static void Method(JsonArray lenses, SourceText text, SemanticModel? model, MethodDeclarationSyntax method, string project)
    {
        if (method.Identifier.ValueText == EntryPoint && method.Modifiers.Any(SyntaxKind.StaticKeyword) && IsMember(method))
        {
            Add(lenses, text, method.Identifier.Span, project, null, LensCommands.Run, LensCommands.Debug, LensCommands.RunTitle, LensCommands.DebugTitle);
        }

        if (!IsMember(method) || !method.Modifiers.Any(SyntaxKind.StaticKeyword) || method.TypeParameterList is not null)
        {
            return;
        }

        string name = FullName(method);
        List<AttributeSyntax> attributes = [.. method.AttributeLists.SelectMany(list => list.Attributes)];
        if (attributes.Any(attribute => Is(attribute, TestAttribute)) && method.ParameterList.Parameters.Count == 0)
        {
            Test(lenses, text, method.Identifier.Span, project, name);
        }

        if (attributes.Any(attribute => Is(attribute, TheoryAttribute)) && method.ParameterList.Parameters.Count > 0)
        {
            foreach (AttributeSyntax data in attributes.Where(attribute => Is(attribute, CaseAttribute)))
            {
                string[] arguments = [.. (data.ArgumentList?.Arguments ?? []).Select(argument => Literal(model, argument.Expression))];
                Test(lenses, text, data.Span, project, name + "(" + string.Join(", ", arguments) + ")");
            }

            if (attributes.Any(attribute => Is(attribute, MemberAttribute)))
            {
                Test(lenses, text, method.Identifier.Span, project, name + "(");
            }
        }
    }

    private static void Test(JsonArray lenses, SourceText text, TextSpan span, string project, string name) =>
        Add(lenses, text, span, project, name, LensCommands.Test, LensCommands.DebugTest, LensCommands.TestTitle, LensCommands.DebugTestTitle);

    private static void Add(JsonArray lenses, SourceText text, TextSpan span, string project, string? test, string run, string debug, string runTitle, string debugTitle)
    {
        foreach ((string command, string title) in new[] { (run, runTitle), (debug, debugTitle) })
        {
            var arguments = new JsonArray(project);
            if (test is not null)
            {
                arguments.Add(test);
            }

            lenses.Add(new JsonObject
            {
                ["range"] = Positions.Range(text, span),
                ["command"] = new JsonObject { ["title"] = title, ["command"] = command, ["arguments"] = arguments },
            });
        }
    }

    private static bool Is(AttributeSyntax attribute, string name)
    {
        string written = attribute.Name switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            _ => string.Empty,
        };
        return written == name || written == name + AttributeSuffix;
    }

    private static bool IsMember(MethodDeclarationSyntax method)
    {
        for (SyntaxNode? parent = method.Parent; parent is not null; parent = parent.Parent)
        {
            if (parent is TypeDeclarationSyntax { TypeParameterList: not null })
            {
                return false;
            }
        }

        return method.Parent is TypeDeclarationSyntax;
    }

    private static string FullName(MethodDeclarationSyntax method)
    {
        var parts = new Stack<string>();
        parts.Push(method.Identifier.ValueText);
        for (SyntaxNode? parent = method.Parent; parent is not null; parent = parent.Parent)
        {
            switch (parent)
            {
                case TypeDeclarationSyntax type:
                    parts.Push(type.Identifier.ValueText);
                    break;
                case BaseNamespaceDeclarationSyntax space:
                    parts.Push(space.Name.ToString());
                    break;
            }
        }

        return string.Join('.', parts);
    }

    private static string Literal(SemanticModel? model, ExpressionSyntax expression)
    {
        Optional<object?> constant = model?.GetConstantValue(expression) ?? default;
        return constant.HasValue ? Format(constant.Value) : expression.ToString();
    }

    private static string Format(object? value) => value switch
    {
        null => "null",
        string text => SymbolDisplay.FormatLiteral(text, true),
        char character => SymbolDisplay.FormatLiteral(character, true),
        bool flag => flag ? "true" : "false",
        float number => number.ToString("R", CultureInfo.InvariantCulture) + "f",
        double number => number.ToString("R", CultureInfo.InvariantCulture),
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };
}
