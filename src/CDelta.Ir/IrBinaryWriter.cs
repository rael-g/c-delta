using System.Buffers.Binary;
using System.Text;

namespace CDelta.Ir;

public static class IrBinaryWriter
{
    private const int Int32Size = 4;
    private const int Int128Size = 16;

    public static byte[] Write(Module module)
    {
        var output = new List<byte>();
        Header(output);
        WriteModule(output, module);
        return [.. output];
    }

    internal static void Header(List<byte> output)
    {
        output.AddRange(IrBinaryFormat.Magic);
        Int(output, unchecked((int)IrBinaryFormat.Version));
    }

    public static byte[] Write(Body body)
    {
        var output = new List<byte>();
        WriteBody(output, body);
        return [.. output];
    }

    internal static void Int(List<byte> output, int value)
    {
        Span<byte> bytes = stackalloc byte[Int32Size];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        output.AddRange(bytes);
    }

    internal static void Wide(List<byte> output, Int128 value)
    {
        Span<byte> bytes = stackalloc byte[Int128Size];
        BinaryPrimitives.WriteInt128LittleEndian(bytes, value);
        output.AddRange(bytes);
    }

    internal static void Bool(List<byte> output, bool value) => output.Add(value ? (byte)1 : (byte)0);

    internal static void Text(List<byte> output, string value)
    {
        Int(output, Encoding.UTF8.GetByteCount(value));
        output.AddRange(Encoding.UTF8.GetBytes(value));
    }

    internal static void Texts(List<byte> output, IReadOnlyList<string> values)
    {
        Int(output, values.Count);
        for (int i = 0; i < values.Count; i++)
        {
            Text(output, values[i]);
        }
    }

    private static void Range(List<byte> output, IdRange range)
    {
        Int(output, range.Start);
        Int(output, range.Count);
    }

    internal static void Span(List<byte> output, SourceSpan span)
    {
        Int(output, span.File.Index);
        Int(output, span.Line);
        Int(output, span.Column);
    }

    private static void Origin(List<byte> output, Origin origin)
    {
        Int(output, (int)origin.Kind);
        Int(output, origin.Language.Index);
        Int(output, origin.ImportId);
        Int(output, origin.Library.Index);
        Int(output, origin.CName.Index);
    }

    private static void Optional(List<byte> output, StringId? id)
    {
        Bool(output, id is not null);
        if (id is { } value)
        {
            Int(output, value.Index);
        }
    }

    private static void Optional(List<byte> output, TypeId? id)
    {
        Bool(output, id is not null);
        if (id is { } value)
        {
            Int(output, value.Index);
        }
    }

    private static void Optional(List<byte> output, FunctionId? id)
    {
        Bool(output, id is not null);
        if (id is { } value)
        {
            Int(output, value.Index);
        }
    }

    private static void WriteModule(List<byte> output, Module module)
    {
        Text(output, module.Name);
        Int(output, (int)module.Stage);
        WriteTarget(output, module.Target);
        WriteTables(output, module);
    }

    internal static void WriteTables(List<byte> output, Module module)
    {
        Texts(output, module.Packages);
        Int(output, module.Sources.Count);
        foreach (SourceFile source in module.Sources)
        {
            Text(output, source.FullPath);
            Text(output, source.DisplayPath);
        }

        Texts(output, module.Strings);
        WriteInterned(output, module);
        Int(output, module.ErrorNames.Count);
        foreach ((string name, int code) in module.ErrorNames)
        {
            Text(output, name);
            Int(output, code);
        }

        WriteSideTables(output, module);
        WriteDeclarations(output, module);
    }

    internal static void WriteTarget(List<byte> output, Target? optional)
    {
        Bool(output, optional is not null);
        if (optional is { } target)
        {
            WriteTargetFields(output, target);
        }
    }

    internal static void WriteTargetFields(List<byte> output, Target target)
    {
        Text(output, target.Triple);
        Int(output, target.PointerSize);
        Int(output, target.CLongSize);
        Int(output, (int)target.WCharType);
        Bool(output, target.CharIsSigned);
        Bool(output, target.NativeInt128);
        Bool(output, target.NativeF16);
        Int(output, (int)target.BitFields);
    }

    private static void WriteInterned(List<byte> output, Module module)
    {
        Int(output, module.Types.Count);
        foreach (TypeNode node in module.Types)
        {
            Int(output, (int)node.Kind);
            Int(output, (int)node.Flags);
            Int(output, node.A);
            Int(output, node.B);
        }

        Int(output, module.Sigs.Count);
        foreach (SigNode node in module.Sigs)
        {
            Int(output, (int)node.Conv);
            Int(output, node.Params.Index);
            Int(output, node.Return.Index);
            Int(output, (int)node.ReturnMode);
            Bool(output, node.Variadic);
        }

        Int(output, module.TypeLists.Count);
        foreach (int[] list in module.TypeLists)
        {
            Int(output, list.Length);
            foreach (int item in list)
            {
                Int(output, item);
            }
        }

        Int(output, module.Constants.Count);
        foreach (ConstNode node in module.Constants)
        {
            Int(output, (int)node.Kind);
            Int(output, node.Type.Index);
            Wide(output, node.Value);
            Int(output, node.Bytes.Index);
            Int(output, node.Items.Index);
            Int(output, node.Offset);
        }

        Int(output, module.Bytes.Count);
        foreach (byte[] data in module.Bytes)
        {
            Int(output, data.Length);
            output.AddRange(data);
        }
    }

    private static void WriteSideTables(List<byte> output, Module module)
    {
        Int(output, module.Attributes.Count);
        foreach (AttributeNode attribute in module.Attributes)
        {
            Int(output, attribute.Name.Index);
            Int(output, attribute.Type.Index);
            Range(output, attribute.Args);
        }

        Int(output, module.AttributeArgs.Count);
        foreach (AttributeArg argument in module.AttributeArgs)
        {
            Int(output, argument.Name.Index);
            Int(output, argument.Value.Index);
        }

        Int(output, module.Params.Count);
        foreach (ParamDecl parameter in module.Params)
        {
            Int(output, parameter.Name.Index);
            Int(output, parameter.Type.Index);
            Int(output, (int)parameter.Mode);
            Bool(output, parameter.NoAlias);
            Bool(output, parameter.Comptime);
            Range(output, parameter.Attributes);
        }

        Int(output, module.TypeParams.Count);
        foreach (StringId name in module.TypeParams)
        {
            Int(output, name.Index);
        }

        Int(output, module.Fields.Count);
        foreach (FieldDecl field in module.Fields)
        {
            Int(output, field.Name.Index);
            Int(output, field.Type.Index);
            Range(output, field.Attributes);
            Int(output, field.BitWidth);
            Int(output, field.Offset);
            Int(output, field.BitOffset);
            Int(output, field.Align);
            Bool(output, field.Span is not null);
            if (field.Span is { } span)
            {
                Span(output, span);
            }
        }

        Int(output, module.EnumMembers.Count);
        foreach (EnumMember member in module.EnumMembers)
        {
            Int(output, member.Name.Index);
            Wide(output, member.Value);
            Range(output, member.Attributes);
        }
    }

    private static void WriteDeclarations(List<byte> output, Module module)
    {
        WriteEnums(output, module);
        WriteOpaques(output, module);
        WriteUnions(output, module);
        WriteCImports(output, module);
        WriteInterfaces(output, module);
        WriteImpls(output, module);
        WriteStructs(output, module);
        WriteGlobals(output, module);
        WriteFunctions(output, module);
        Int(output, module.Bodies.Count);
        foreach (Body? body in module.Bodies)
        {
            Bool(output, body is not null);
            if (body is not null)
            {
                WriteBody(output, body);
            }
        }
    }

    private static void WriteEnums(List<byte> output, Module module)
    {
        Int(output, module.Enums.Count);
        foreach (EnumDecl declaration in module.Enums)
        {
            Int(output, declaration.Key.Index);
            Int(output, declaration.Name.Index);
            Span(output, declaration.Span);
            Origin(output, declaration.Origin);
            Range(output, declaration.Attributes);
            Int(output, declaration.Underlying.Index);
            Bool(output, declaration.Exhaustive);
            Range(output, declaration.Members);
            Int(output, declaration.ExportName.Index);
            Optional(output, declaration.Namespace);
            Bool(output, declaration.Partial);
            Optional(output, declaration.Declaring);
        }
    }

    private static void WriteOpaques(List<byte> output, Module module)
    {
        Int(output, module.Opaques.Count);
        foreach (OpaqueDecl declaration in module.Opaques)
        {
            Int(output, declaration.Key.Index);
            Int(output, declaration.Name.Index);
            Span(output, declaration.Span);
            Origin(output, declaration.Origin);
            Range(output, declaration.Attributes);
            Optional(output, declaration.Namespace);
            Optional(output, declaration.Declaring);
        }
    }

    private static void WriteUnions(List<byte> output, Module module)
    {
        Int(output, module.Unions.Count);
        foreach (UnionDecl declaration in module.Unions)
        {
            Int(output, declaration.Key.Index);
            Int(output, declaration.Name.Index);
            Span(output, declaration.Span);
            Int(output, declaration.Interface.Index);
            Range(output, declaration.Members);
            Int(output, declaration.Tag.Index);
            Int(output, declaration.Size);
            Int(output, declaration.Alignment);
            Optional(output, declaration.Namespace);
            Optional(output, declaration.Declaring);
        }

        Int(output, module.UnionMembers.Count);
        foreach (TypeId member in module.UnionMembers)
        {
            Int(output, member.Index);
        }
    }

    private static void WriteCImports(List<byte> output, Module module)
    {
        Int(output, module.CImports.Count);
        foreach (CImportDecl import in module.CImports)
        {
            Texts(output, import.Headers);
            Texts(output, import.Defines);
            Texts(output, import.IncludeDirs);
        }
    }

    private static void WriteInterfaces(List<byte> output, Module module)
    {
        Int(output, module.Interfaces.Count);
        foreach (InterfaceDecl declaration in module.Interfaces)
        {
            Int(output, declaration.Key.Index);
            Int(output, declaration.Name.Index);
            Span(output, declaration.Span);
            Range(output, declaration.TypeParams);
            Range(output, declaration.Methods);
            Range(output, declaration.Bases);
            Optional(output, declaration.Namespace);
            Bool(output, declaration.Partial);
            Optional(output, declaration.Declaring);
            Bool(output, declaration.Thin);
        }

        Int(output, module.InterfaceMethods.Count);
        foreach (InterfaceMethod method in module.InterfaceMethods)
        {
            Int(output, method.Name.Index);
            Bool(output, method.IsStatic);
            Int(output, method.Sig.Index);
            Int(output, method.Default.Index);
        }

        Int(output, module.InterfaceBases.Count);
        foreach (TypeId contract in module.InterfaceBases)
        {
            Int(output, contract.Index);
        }
    }

    private static void WriteImpls(List<byte> output, Module module)
    {
        Int(output, module.Impls.Count);
        foreach (ImplDecl declaration in module.Impls)
        {
            Int(output, declaration.Key.Index);
            Int(output, declaration.Type.Index);
            Int(output, declaration.Interface.Index);
            Range(output, declaration.Methods);
        }

        Int(output, module.ImplMethods.Count);
        foreach (ImplMethod method in module.ImplMethods)
        {
            Int(output, method.Name.Index);
            Int(output, method.Function.Index);
            Int(output, method.TypeArgs.Index);
        }

        Int(output, module.ConstrainedRefs.Count);
        foreach (ConstrainedRef reference in module.ConstrainedRefs)
        {
            Int(output, reference.Param.Index);
            Int(output, reference.Interface.Index);
            Int(output, reference.Method.Index);
        }
    }

    private static void WriteStructs(List<byte> output, Module module)
    {
        Int(output, module.Structs.Count);
        foreach (StructDecl declaration in module.Structs)
        {
            Int(output, declaration.Key.Index);
            Int(output, declaration.Name.Index);
            Span(output, declaration.Span);
            Origin(output, declaration.Origin);
            Range(output, declaration.Attributes);
            Range(output, declaration.Fields);
            Int(output, (int)declaration.Layout);
            Int(output, declaration.Pack);
            Int(output, declaration.MinSize);
            Int(output, declaration.Size);
            Int(output, declaration.Alignment);
            Range(output, declaration.TypeParams);
            Int(output, declaration.MinAlign);
            Int(output, declaration.ExportName.Index);
            Optional(output, declaration.Namespace);
            Bool(output, declaration.Partial);
            Optional(output, declaration.Declaring);
        }
    }

    private static void WriteGlobals(List<byte> output, Module module)
    {
        Int(output, module.Globals.Count);
        foreach (GlobalDecl declaration in module.Globals)
        {
            Int(output, declaration.Key.Index);
            Int(output, declaration.Name.Index);
            Span(output, declaration.Span);
            Origin(output, declaration.Origin);
            Range(output, declaration.Attributes);
            Int(output, declaration.Type.Index);
            Bool(output, declaration.Mutable);
            Bool(output, declaration.ThreadLocal);
            Int(output, declaration.Initializer.Index);
            Int(output, (int)declaration.Linkage);
            Int(output, declaration.ExportName.Index);
            Int(output, declaration.Section.Index);
            Int(output, declaration.Alignment);
            Bool(output, declaration.ExportWeak);
            Optional(output, declaration.ComptimeInitializer);
            Range(output, declaration.TypeParams);
        }
    }

    private static void WriteFunctions(List<byte> output, Module module)
    {
        Int(output, module.Functions.Count);
        foreach (FunctionDecl declaration in module.Functions)
        {
            Int(output, declaration.Key.Index);
            Int(output, declaration.Name.Index);
            Span(output, declaration.Span);
            Origin(output, declaration.Origin);
            Range(output, declaration.Attributes);
            Range(output, declaration.Params);
            Bool(output, declaration.Variadic);
            Int(output, declaration.Return.Index);
            Int(output, (int)declaration.ReturnMode);
            Int(output, (int)declaration.Conv);
            Int(output, (int)declaration.Linkage);
            Int(output, declaration.ExportName.Index);
            Bool(output, declaration.ExportWeak);
            Int(output, declaration.Section.Index);
            Int(output, (int)declaration.Inline);
            Int(output, (int)declaration.Safety);
            Range(output, declaration.TypeParams);
            Bool(output, declaration.MacroTemplate);
        }
    }

    internal static void WriteBody(List<byte> output, Body body)
    {
        Int(output, body.Locals.Count);
        foreach (LocalDecl local in body.Locals)
        {
            Int(output, local.Name.Index);
            Int(output, local.Type.Index);
            Int(output, (int)local.Kind);
            Span(output, local.Span);
        }

        Int(output, body.Blocks.Count);
        foreach (Block block in body.Blocks)
        {
            WriteBlock(output, block);
        }

        Int(output, body.Statements.Count);
        foreach (Statement statement in body.Statements)
        {
            Int(output, (int)statement.Kind);
            Int(output, statement.Place.Index);
            Int(output, statement.Rvalue.Index);
            Int(output, statement.Operand.Index);
            Int(output, statement.Aux);
            Int(output, statement.Message.Index);
            Span(output, statement.Span);
        }

        Int(output, body.Places.Count);
        foreach (Place place in body.Places)
        {
            Int(output, (int)place.Base);
            Int(output, place.Id);
            Range(output, place.Projections);
            Int(output, place.Args);
        }

        Int(output, body.Projections.Count);
        foreach (Projection projection in body.Projections)
        {
            Int(output, (int)projection.Kind);
            Int(output, projection.Value);
        }

        WriteValues(output, body);
    }

    private static void WriteBlock(List<byte> output, Block block)
    {
        Int(output, block.Statements.Count);
        foreach (StatementId statement in block.Statements)
        {
            Int(output, statement.Index);
        }

        Bool(output, block.Terminator is not null);
        if (block.Terminator is not { } terminator)
        {
            return;
        }

        Int(output, (int)terminator.Kind);
        Int(output, terminator.Operand.Index);
        Int(output, terminator.Then.Index);
        Int(output, terminator.Else.Index);
        Range(output, terminator.Cases);
        Int(output, (int)terminator.Mode);
        Span(output, terminator.Span);
    }

    private static void WriteValues(List<byte> output, Body body)
    {
        Int(output, body.Operands.Count);
        foreach (Operand operand in body.Operands)
        {
            Int(output, (int)operand.Kind);
            Int(output, operand.A);
            Int(output, operand.B);
        }

        Int(output, body.Rvalues.Count);
        foreach (Rvalue rvalue in body.Rvalues)
        {
            Int(output, (int)rvalue.Kind);
            Int(output, rvalue.Op);
            Int(output, (int)rvalue.Mode);
            Int(output, rvalue.A.Index);
            Int(output, rvalue.B.Index);
            Int(output, rvalue.Type.Index);
            Int(output, (int)rvalue.Callee);
            Int(output, rvalue.CalleeId);
            Range(output, rvalue.Args);
            Int(output, rvalue.Place.Index);
            Int(output, rvalue.Aux);
        }

        Int(output, body.Args.Count);
        foreach (OperandId argument in body.Args)
        {
            Int(output, argument.Index);
        }

        Int(output, body.SwitchCases.Count);
        foreach (SwitchCase switchCase in body.SwitchCases)
        {
            Int(output, switchCase.Value.Index);
            Int(output, switchCase.Target.Index);
        }
    }
}
