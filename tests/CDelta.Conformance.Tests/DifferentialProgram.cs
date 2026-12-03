using System.Globalization;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CDelta.Conformance.Tests;

internal static class DifferentialProgram
{
    private const string EntryName = "Main";
    private const string Prefix = "Interpreted";

    public static string Rewrite(string source)
    {
        CompilationUnitSyntax unit = CSharpSyntaxTree.ParseText(source).GetCompilationUnitRoot();
        ClassDeclarationSyntax owner = unit.DescendantNodes().OfType<ClassDeclarationSyntax>()
            .Single(type => type.Members.OfType<MethodDeclarationSyntax>().Any(method => method.Identifier.Text == EntryName));
        MethodDeclarationSyntax[] compared = [.. owner.Members.OfType<MethodDeclarationSyntax>().Where(IsCompared)];
        if (compared.Length == 0)
        {
            throw new InvalidOperationException("the program has no function to compare");
        }

        var members = new StringBuilder();
        var entry = new StringBuilder("static unsafe int Main() {\n");
        for (int i = 0; i < compared.Length; i++)
        {
            string index = i.ToString(CultureInfo.InvariantCulture);
            string type = compared[i].ReturnType.ToString();
            string name = compared[i].Identifier.Text;
            members.Append("public static readonly ").Append(type).Append(' ').Append(Prefix).Append(index).Append(" = ").Append(name).Append("();\n");
            entry.Append("{ ").Append(type).Append(" a = ").Append(Prefix).Append(index).Append("; ").Append(type).Append(" b = ").Append(name)
                .Append("(); if (Differs((byte*)&a, (byte*)&b, sizeof(").Append(type).Append("))) return ").Append(i + 1).Append("; }\n");
        }

        entry.Append("return 0; }\n");
        members.Append(entry).Append("static unsafe bool Differs(byte* a, byte* b, int size) { for (int i = 0; i < size; i++) if (a[i] != b[i]) return true; return false; }\n");

        ClassDeclarationSyntax emptied = owner.RemoveNode(
            owner.Members.OfType<MethodDeclarationSyntax>().Single(method => method.Identifier.Text == EntryName),
            SyntaxRemoveOptions.KeepNoTrivia)!;
        SyntaxList<MemberDeclarationSyntax> added = ((ClassDeclarationSyntax)SyntaxFactory.ParseMemberDeclaration("class Added {\n" + members + "}")!).Members;
        return unit.ReplaceNode(owner, emptied.AddMembers([.. added])).ToFullString();
    }

    private static bool IsCompared(MethodDeclarationSyntax method) =>
        method.Identifier.Text != EntryName
        && method.Modifiers.Any(SyntaxKind.StaticKeyword)
        && method.TypeParameterList is null
        && method.ParameterList.Parameters.Count == 0
        && method.AttributeLists.Count == 0
        && method.ReturnType.ToString() != "void";
}
