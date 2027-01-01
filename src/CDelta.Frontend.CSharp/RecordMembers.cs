using System.Text;
using CDelta.Ir;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using TypeKind = CDelta.Ir.TypeKind;

namespace CDelta.Frontend.CSharp;

internal sealed class RecordMembers(CSharpFrontend frontend)
{
    private const string PrintMembersName = "PrintMembers";
    private const string RuneName = "System.Text.Rune";
    private const string TextContractName = "Std.IRecordText";
    private const string TextHelperName = "Std.RecordText";
    private const string TextContractMethod = "Write";
    private const string TextLiteralMethod = "Literal";
    private const string TextMemberMethod = "Member";
    private const string SinkName = "sink";

    private readonly Dictionary<FunctionId, INamedTypeSymbol> _texts = [];

    public static bool IsRecordStruct(INamedTypeSymbol type) =>
        type is { IsRecord: true, TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct };

    public static bool IsGenerated(IMethodSymbol method) =>
        IsRecordStruct(method.ContainingType)
        && method.IsImplicitlyDeclared
        && method.MethodKind is MethodKind.Ordinary or MethodKind.UserDefinedOperator
        && !method.DeclaringSyntaxReferences.IsEmpty;

    public static IPropertySymbol? PositionalProperty(INamedTypeSymbol type, IParameterSymbol parameter) =>
        IsRecordStruct(type)
            ? type.GetMembers(parameter.Name).OfType<IPropertySymbol>().FirstOrDefault(IsPositional)
            : null;

    public static bool IsPositional(IPropertySymbol property) =>
        property.DeclaringSyntaxReferences is [{ } reference, ..] && reference.GetSyntax() is ParameterSyntax;

    public static IMethodSymbol? DeclaredOverride(INamedTypeSymbol type, string name) =>
        type.GetMembers(name).OfType<IMethodSymbol>().FirstOrDefault(method => method is { IsOverride: true, IsImplicitlyDeclared: false, Parameters.Length: 0 });

    private static IMethodSymbol? DeclaredPrintMembers(INamedTypeSymbol type) =>
        type.GetMembers(PrintMembersName).OfType<IMethodSymbol>().FirstOrDefault(method =>
            method is { IsImplicitlyDeclared: false, ReturnType.SpecialType: SpecialType.System_Boolean, Parameters.Length: 1 }
            && CompilationFactory.IsRecordSupport(method.Parameters[0].Type));

    public Body LowerAppend(FunctionId function, IMethodSymbol append)
    {
        Module module = frontend.Module;
        FunctionDecl declaration = module.Functions[function.Index];
        SourceSpan span = declaration.Span;
        var body = new Body();
        var builder = new FunctionBuilder(module, body);
        var parameters = new List<LocalId>();
        for (int i = 0; i < declaration.Params.Count; i++)
        {
            ParamDecl parameter = module.Params[declaration.Params.Start + i];
            parameters.Add(builder.NewLocal(module.Text(parameter.Name), parameter.Type, LocalKind.Param, span));
        }

        builder.SetBlock(builder.NewBlock());
        IMethodSymbol member = TextHelper(TextMemberMethod);
        TypeId sink = frontend.Types.ParameterType(member.Parameters[0], member.Locations[0]);
        OperandId word = builder.Copy(builder.Project(builder.DerefPlace(parameters[0]), ProjectionKind.Field, 0));
        TypeId pointer = module.Types[sink.Index].Kind == TypeKind.Ptr ? sink : frontend.Builder.Pointer(sink, TypeFlags.None);
        OperandId target = Temporary(builder, pointer, builder.Cast(CastKind.IntPtr, ArithMode.Default, word, pointer), span);
        OperandId value = builder.Copy(builder.LocalPlace(parameters[1]));
        if (append.Parameters[0].Type.SpecialType == SpecialType.System_Char)
        {
            value = AsRune(builder, value, span);
        }

        builder.CallStatement(
            builder.CallDirect(
                frontend.Declare(member),
                [target, builder.Const(frontend.Builder.BytesConstant(frontend.Types.Map(member.Parameters[1].Type, member.Locations[0]), [])), value],
                [IrTyper.OfOperand(module, body, value)]),
            span);
        builder.Return(builder.Copy(builder.DerefPlace(parameters[0])), span);
        return body;
    }

    private OperandId AsRune(FunctionBuilder builder, OperandId character, SourceSpan span)
    {
        INamedTypeSymbol rune = frontend.Compilation.GetTypeByMetadataName(RuneName)!;
        LocalId encoded = builder.NewLocal(null, frontend.Types.Map(rune, Location.None), LocalKind.Temp, span);
        TypeId integer = frontend.Builder.Primitive(TypeKind.I32);
        OperandId scalar = Temporary(builder, integer, builder.Cast(CastKind.IntInt, ArithMode.Wrap, character, integer), span);
        builder.Assign(builder.Project(builder.LocalPlace(encoded), ProjectionKind.Field, 0), builder.Use(scalar), span);
        return builder.Copy(builder.LocalPlace(encoded));
    }

    private IMethodSymbol TextHelper(string method) =>
        frontend.Compilation.GetTypeByMetadataName(TextHelperName)!.GetMembers(method).OfType<IMethodSymbol>().Single();

    public bool Owns(FunctionId function) => _texts.ContainsKey(function);

    public Body? Lower(FunctionId function, IMethodSymbol member)
    {
        Module module = frontend.Module;
        FunctionDecl declaration = module.Functions[function.Index];
        var body = new Body();
        var builder = new FunctionBuilder(module, body);
        SourceSpan span = declaration.Span;
        var parameters = new List<LocalId>();
        for (int i = 0; i < declaration.Params.Count; i++)
        {
            ParamDecl parameter = module.Params[declaration.Params.Start + i];
            parameters.Add(builder.NewLocal(module.Text(parameter.Name), parameter.Type, LocalKind.Param, span));
        }

        builder.SetBlock(builder.NewBlock());
        TypeId boolean = frontend.Builder.Primitive(TypeKind.Bool);
        OperandId Value(int index) => builder.Copy(builder.LocalPlace(parameters[index]));
        OperandId Self() => builder.Copy(builder.DerefPlace(parameters[0]));
        OperandId Equal(OperandId left, OperandId right) =>
            Temporary(builder, boolean, builder.Intrinsic(IrTyper.ValueEqlIntrinsic, [left, right]), span);
        switch (member.Name)
        {
            case WellKnownMemberNames.ObjectEquals when member.Parameters is [{ Type: { } other }] && SymbolEqualityComparer.Default.Equals(other, member.ContainingType):
                builder.Return(Equal(Self(), Value(1)), span);
                return body;
            case WellKnownMemberNames.ObjectGetHashCode:
                TypeId integer = frontend.Builder.Primitive(TypeKind.I32);
                builder.Return(Temporary(builder, integer, builder.Intrinsic(IrTyper.ValueHashIntrinsic, [Self()]), span), span);
                return body;
            case WellKnownMemberNames.EqualityOperatorName:
                builder.Return(Equal(Value(0), Value(1)), span);
                return body;
            case WellKnownMemberNames.InequalityOperatorName:
                builder.Return(Temporary(builder, boolean, builder.Unop(UnOp.Not, ArithMode.Default, Equal(Value(0), Value(1))), span), span);
                return body;
            case WellKnownMemberNames.DeconstructMethodName:
                for (int i = 0; i < member.Parameters.Length; i++)
                {
                    ISymbol read = member.ContainingType.GetMembers(member.Parameters[i].Name).First(found => found is IFieldSymbol or IPropertySymbol);
                    OperandId part = Read(builder, parameters[0], read, span);
                    builder.Assign(builder.DerefPlace(parameters[i + 1]), builder.Use(part), span);
                }

                builder.Return(OperandId.None, span);
                return body;
            default:
                return null;
        }
    }

    public void DeclareText(INamedTypeSymbol type, TypeId concrete, TypeListId arguments)
    {
        if (ContractOf(type) is not { } contract)
        {
            return;
        }

        Location location = type.Locations.FirstOrDefault() ?? Location.None;
        Module module = frontend.Module;
        IMethodSymbol write = contract.GetMembers(TextContractMethod).OfType<IMethodSymbol>().Single();
        ParamDecl[] parameters =
        [
            new(module.Intern("this"), frontend.Builder.Pointer(frontend.Types.Map(type.OriginalDefinition, location), TypeFlags.None), ParamMode.Ref),
            new(module.Intern(SinkName), frontend.Types.ParameterType(write.Parameters[0], location), ParamMode.Ref),
        ];
        string name = type.ToDisplayString() + "." + TextContractMethod;
        string key = frontend.KeyFor(type.OriginalDefinition) + ":text";
        if (!_declared.TryGetValue(type.OriginalDefinition, out FunctionId function))
        {
            function = frontend.Builder.DeclareFunction(
                key,
                name,
                frontend.SpanOf(location),
                Origin.Synthetic,
                parameters,
                false,
                frontend.Builder.Primitive(TypeKind.Void),
                CallConv.Default,
                LinkageKind.Internal,
                null,
                [],
                ParamMode.Value);
            frontend.Builder.SetTypeParams(function, [.. TypeMapper.AllTypeParameters(type.OriginalDefinition).Select(parameter => parameter.Name)]);
            frontend.ReserveSymbol();
            _declared.Add(type.OriginalDefinition, function);
            _texts.Add(function, type.OriginalDefinition);
        }

        TypeId interfaceType = frontend.Types.InterfaceType(contract, location);
        frontend.Builder.DeclareImpl(
            frontend.KeyFor(type) + ":" + IrPrinter.TypeText(module, interfaceType),
            concrete,
            interfaceType,
            [new ImplMethod(module.Intern(TextContractMethod), function, arguments)]);
    }

    private readonly Dictionary<INamedTypeSymbol, FunctionId> _declared = new(SymbolEqualityComparer.Default);

    public Body LowerText(FunctionId function)
    {
        INamedTypeSymbol type = _texts[function];
        Module module = frontend.Module;
        FunctionDecl declaration = module.Functions[function.Index];
        SourceSpan span = declaration.Span;
        var body = new Body();
        var builder = new FunctionBuilder(module, body);
        LocalId self = builder.NewLocal("this", module.Params[declaration.Params.Start].Type, LocalKind.Param, span);
        LocalId sink = builder.NewLocal(SinkName, module.Params[declaration.Params.Start + 1].Type, LocalKind.Param, span);
        builder.SetBlock(builder.NewBlock());
        INamedTypeSymbol helper = ContractOf(type)!.ContainingAssembly.GetTypeByMetadataName(TextHelperName)!;
        IMethodSymbol literal = helper.GetMembers(TextLiteralMethod).OfType<IMethodSymbol>().Single();
        IMethodSymbol member = helper.GetMembers(TextMemberMethod).OfType<IMethodSymbol>().Single();

        void Call(IMethodSymbol target, IReadOnlyList<TypeId> typeArguments, string text, OperandId? value)
        {
            FunctionId callee = frontend.Declare(target);
            TypeId bytes = frontend.Types.Map(target.Parameters[1].Type, target.Locations[0]);
            List<OperandId> arguments =
            [
                builder.Copy(builder.LocalPlace(sink)),
                builder.Const(frontend.Builder.BytesConstant(bytes, Encoding.UTF8.GetBytes(text))),
            ];
            if (value is { } shown)
            {
                arguments.Add(shown);
            }

            builder.CallStatement(builder.CallDirect(callee, arguments, typeArguments), span);
        }

        if (DeclaredOverride(type, WellKnownMemberNames.ObjectToString) is { } declared)
        {
            OperandId text = CallOnSelf(builder, self, declared, span);
            Call(member, [IrTyper.OfOperand(module, builder.Body, text)], "", text);
            builder.Return(OperandId.None, span);
            return body;
        }

        if (DeclaredPrintMembers(type) is { } print)
        {
            CallPrintMembers(builder, self, sink, print, type.Name, literal, Call, span);
            return body;
        }

        List<ISymbol> shownMembers = [.. type.GetMembers().Where(IsShown)];
        for (int i = 0; i < shownMembers.Count; i++)
        {
            OperandId value = Read(builder, self, shownMembers[i], span);
            ITypeSymbol valueType = shownMembers[i] is IPropertySymbol property ? property.Type : ((IFieldSymbol)shownMembers[i]).Type;
            frontend.Primitives.Ensure(valueType);
            string label = (i == 0 ? type.Name + " { " : ", ") + shownMembers[i].Name + " = ";
            Call(member, [IrTyper.OfOperand(module, builder.Body, value)], label, value);
        }

        Call(literal, [], shownMembers.Count == 0 ? type.Name + " { }" : " }", null);
        builder.Return(OperandId.None, span);
        return body;
    }

    private void CallPrintMembers(
        FunctionBuilder builder,
        LocalId self,
        LocalId sink,
        IMethodSymbol print,
        string name,
        IMethodSymbol literal,
        Action<IMethodSymbol, IReadOnlyList<TypeId>, string, OperandId?> call,
        SourceSpan span)
    {
        Module module = frontend.Module;
        Location location = print.Locations[0];
        ITypeSymbol builderType = print.Parameters[0].Type;
        LocalId text = builder.NewLocal(null, frontend.Types.Map(builderType, location), LocalKind.Temp, span);
        TypeId integer = frontend.Builder.Primitive(TypeKind.ISize);
        OperandId word = Temporary(builder, integer, builder.Cast(CastKind.PtrInt, ArithMode.Default, builder.Copy(builder.LocalPlace(sink)), integer), span);
        builder.Assign(builder.Project(builder.LocalPlace(text), ProjectionKind.Field, 0), builder.Use(word), span);
        call(literal, [], name + " { ", null);
        OperandId printed = CallOnSelf(builder, self, print, span, builder.Copy(builder.LocalPlace(text)));
        BlockId some = builder.NewBlock();
        BlockId none = builder.NewBlock();
        BlockId done = builder.NewBlock();
        builder.Branch(printed, some, none, span);
        builder.SetBlock(some);
        call(literal, [], " }", null);
        builder.Goto(done, span);
        builder.SetBlock(none);
        call(literal, [], "}", null);
        builder.Goto(done, span);
        builder.SetBlock(done);
        builder.Return(OperandId.None, span);
    }

    private OperandId CallOnSelf(FunctionBuilder builder, LocalId self, IMethodSymbol method, SourceSpan span, params OperandId[] arguments)
    {
        Module module = frontend.Module;
        Location location = method.Locations.FirstOrDefault() ?? Location.None;
        FunctionId callee = frontend.Declare(method);
        TypeId receiver = module.Params[module.Functions[callee.Index].Params.Start].Type;
        bool mutable = !module.Types[receiver.Index].Flags.HasFlag(TypeFlags.Const);
        OperandId address = Temporary(builder, receiver, builder.Addr(builder.DerefPlace(self), mutable), span);
        List<TypeId> typeArguments = [.. TypeMapper.AllTypeParameters(method.ContainingType).Select(parameter => frontend.Types.Map(parameter, location))];
        TypeId result = frontend.Types.Map(method.ReturnType, location);
        return Temporary(builder, result, builder.CallDirect(callee, [address, .. arguments], typeArguments), span);
    }

    private static bool IsShown(ISymbol member) => member switch
    {
        IFieldSymbol field => field is { IsStatic: false, IsImplicitlyDeclared: false, DeclaredAccessibility: Accessibility.Public },
        IPropertySymbol property => property is { IsStatic: false, IsIndexer: false, DeclaredAccessibility: Accessibility.Public, GetMethod: not null },
        _ => false,
    };

    private INamedTypeSymbol? ContractOf(INamedTypeSymbol type) =>
        type.DeclaringSyntaxReferences is [{ } reference, ..]
            ? frontend.ModelOf(reference.SyntaxTree).Compilation.GetTypeByMetadataName(TextContractName)
            : null;

    private OperandId Read(FunctionBuilder builder, LocalId self, ISymbol member, SourceSpan span)
    {
        Location location = member.Locations.FirstOrDefault() ?? Location.None;
        INamedTypeSymbol owner = member.ContainingType;
        if (member is IFieldSymbol field)
        {
            PlaceId stored = builder.Project(builder.DerefPlace(self), ProjectionKind.Field, frontend.Types.FieldIndex(owner, field));
            return Temporary(builder, IrTyper.OfPlace(frontend.Module, builder.Body, stored), builder.Use(builder.Copy(stored)), span);
        }

        var property = (IPropertySymbol)member;
        IMethodSymbol getter = property.GetMethod!;
        FunctionId callee = frontend.Declare(getter);
        bool readOnly = frontend.IsReadOnlyMember(getter);
        TypeId receiver = frontend.Module.Params[frontend.Module.Functions[callee.Index].Params.Start].Type;
        OperandId address = Temporary(builder, receiver, builder.Addr(builder.DerefPlace(self), !readOnly), span);
        List<TypeId> arguments = [.. TypeMapper.AllTypeArguments(owner).Select(argument => frontend.Types.Map(argument, location))];
        TypeId produced = frontend.Types.ReferenceType(frontend.ReturnTypeOf(getter, location), getter.RefKind);
        OperandId result = Temporary(builder, produced, builder.CallDirect(callee, [address], arguments), span);
        if (getter.RefKind == RefKind.None)
        {
            return result;
        }

        LocalId held = builder.NewLocal(null, produced, LocalKind.Temp, span);
        builder.Assign(builder.LocalPlace(held), builder.Use(result), span);
        return Temporary(builder, frontend.Types.Map(property.Type, location), builder.Use(builder.Copy(builder.DerefPlace(held))), span);
    }

    private static OperandId Temporary(FunctionBuilder builder, TypeId type, RvalueId value, SourceSpan span)
    {
        LocalId local = builder.NewLocal(null, type, LocalKind.Temp, span);
        builder.Assign(builder.LocalPlace(local), value, span);
        return builder.Copy(builder.LocalPlace(local));
    }
}
