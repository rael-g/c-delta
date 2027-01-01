using CDelta.Frontend.CSharp.Rules;
using CDelta.Ir;
using Microsoft.CodeAnalysis;
using TypeKind = CDelta.Ir.TypeKind;

namespace CDelta.Frontend.CSharp;

internal sealed partial class TypeMapper(ModuleBuilder builder, Func<Location, SourceSpan> spanOf)
{
    private const string FlexibleAttributeType = "CDelta.CFlexibleAttribute";
    private const string Language = "csharp";
    private const string ArgumentConstantField = "constant";
    public const string ArgumentInfoName = "ArgumentInfo";
    public const string MethodInfoName = "MethodInfo";
    private const string DeclaringTypeField = "declaring";
    private const string MethodIndexField = "index";
    private const int SequentialLayout = 0;
    private const int HandleSize = 16;
    private const int ExplicitLayout = 2;
    private const int AutoLayout = 3;

    private static readonly SymbolDisplayFormat _nameFormat = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces);

    private readonly Dictionary<INamedTypeSymbol, StructId> _structs = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<INamedTypeSymbol, EnumId> _enums = new(SymbolEqualityComparer.Default);

    public Func<INamedTypeSymbol?, int> ImportIdOf { get; set; } = _ => -1;

    public Func<SyntaxTree, SemanticModel> ModelOf { get; set; } = _ => throw new InvalidOperationException("no semantic model");

    public Func<ISymbol, DeclarationCopier?> ImportedOf { get; set; } = _ => null;

    public Func<INamedTypeSymbol, IReadOnlyList<INamedTypeSymbol>> ImplementersOf { get; set; } = _ => [];

    public Func<IMethodSymbol, FunctionId> DefaultOf { get; set; } = _ => FunctionId.None;

    public PrimaryConstructors Primary { get; set; } = new(_ => throw new InvalidOperationException("no semantic model"));

    public const string SelfParameter = "Self";

    private readonly Dictionary<INamedTypeSymbol, UnionId> _unions = new(SymbolEqualityComparer.Default);

    public Func<ISymbol, string> KeyFor { get; init; } = symbol => symbol.GetDocumentationCommentId()![2..];

    public Action<INamedTypeSymbol, StructId> StructDefined { get; set; } = (_, _) => { };

    private readonly Dictionary<INamedTypeSymbol, InterfaceId> _interfaces = new(SymbolEqualityComparer.Default);

    private readonly Dictionary<INamedTypeSymbol, TypeId> _opaques = new(SymbolEqualityComparer.Default);

    private Origin OriginOf(INamedTypeSymbol type)
    {
        int import = ImportIdOf(type.ContainingType);
        return import < 0
            ? Origin.FromSource(builder.Module.Intern(Language))
            : new Origin(OriginKind.CHeader, StringId.None, import, StringId.None, builder.Module.Intern(CSharpFrontend.CNameOf(type)));
    }

    private static bool IsOpaque(INamedTypeSymbol type) =>
        type.TypeKind == Microsoft.CodeAnalysis.TypeKind.Struct && type.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "CDelta.OpaqueAttribute");

    private TypeId OpaqueOf(INamedTypeSymbol type, Location location)
    {
        type = type.OriginalDefinition;
        if (_opaques.TryGetValue(type, out TypeId existing))
        {
            return existing;
        }

        if (ImportedOf(type) is { } copier)
        {
            OpaqueId copied = copier.OpaqueNamed(CSharpFrontend.CNameOf(type))
                ?? throw new UnsupportedConstructException("the type " + CSharpFrontend.CNameOf(type) + " is not in the declarations read from its headers", location);
            TypeId copiedType = builder.OpaqueType(copied);
            _opaques[type] = copiedType;
            Scope(copied, type);
            return copiedType;
        }

        OpaqueId declared = builder.DeclareOpaque(
            KeyFor(type),
            type.ToDisplayString(_nameFormat),
            spanOf(location),
            OriginOf(type));
        TypeId id = builder.OpaqueType(declared);
        _opaques[type] = id;
        Scope(declared, type);
        return id;
    }

    private void Scope(OpaqueId id, INamedTypeSymbol type)
    {
        Module module = builder.Module;
        module.Opaques[id.Index] = module.Opaques[id.Index] with { Namespace = NamespaceOf(type) };
        TypeId? declaring = DeclaringOf(type, false);
        module.Opaques[id.Index] = module.Opaques[id.Index] with { Declaring = declaring };
    }

    private static bool IsReflectionStruct(INamedTypeSymbol type) =>
        type is
        {
            Name: "FieldInfo" or "EnumMemberInfo" or "AttributeInfo" or "ParameterInfo" or ArgumentInfoName or MethodInfoName or "PropertyInfo"
                or "SourceLocation" or "Compilation" or "InputInfo" or "ReferenceInfo" or "SourceOutput" or "DiagnosticOutput",
            ContainingNamespace.Name: "CDelta",
            ContainingType: null,
        };

    public INamedTypeSymbol? SymbolOf(StructId structure) => _structs.FirstOrDefault(entry => entry.Value == structure).Key;

    public INamedTypeSymbol? SymbolOf(InterfaceId contract) => _interfaces.FirstOrDefault(entry => entry.Value == contract).Key;

    public static IEnumerable<ITypeParameterSymbol> AllTypeParameters(INamedTypeSymbol type) =>
        (type.ContainingType is { } outer ? AllTypeParameters(outer) : []).Concat(type.TypeParameters);

    public static IEnumerable<ITypeSymbol> AllTypeArguments(INamedTypeSymbol type) =>
        (type.ContainingType is { } outer ? AllTypeArguments(outer) : []).Concat(type.TypeArguments);

    public StructId StructOf(INamedTypeSymbol type, Location location)
    {
        type = type.OriginalDefinition;
        if (_structs.TryGetValue(type, out StructId existing))
        {
            return existing;
        }

        if (HandledMembers.IsHandle(type))
        {
            return HandleStruct(type, location);
        }

        if (type.TypeKind != Microsoft.CodeAnalysis.TypeKind.Struct || (!type.Locations.Any(l => l.IsInSource) && !IsReflectionStruct(type) && !BodyLowerer.IsEqualityComparer(type)))
        {
            throw new UnsupportedConstructException("the type " + type.ToDisplayString() + " is not supported yet", location);
        }

        if (ImportedOf(type) is { } copier)
        {
            StructId copied = copier.StructNamed(CSharpFrontend.CNameOf(type))
                ?? throw new UnsupportedConstructException("the type " + CSharpFrontend.CNameOf(type) + " is not in the declarations read from its headers", location);
            _structs.Add(type, copied);
            builder.Module.Structs[copied.Index] = builder.Module.Structs[copied.Index] with { Namespace = NamespaceOf(type), Declaring = DeclaringOf(type, false) };
            return copied;
        }

        (StructLayoutKind layout, int pack, int minSize) = LayoutOf(type);
        if (layout == StructLayoutKind.Auto && CTables.PrefixOf(type) is not null)
        {
            layout = StructLayoutKind.C;
        }

        Module module = builder.Module;
        StructId id = builder.BeginStruct(
            KeyFor(type),
            type.ToDisplayString(_nameFormat),
            spanOf(type.Locations[0]),
            OriginOf(type),
            layout,
            pack,
            minSize,
            []);
        _structs.Add(type, id);
        module.Structs[id.Index] = module.Structs[id.Index] with { Namespace = NamespaceOf(type), Partial = IsPartial(type) };
        builder.SetStructTypeParams(id, [.. AllTypeParameters(type).Select(parameter => parameter.Name)]);
        if (DocOf(type) is { } structDoc && ExportNameOf(type) is not null)
        {
            builder.AddDoc(id, structDoc);
        }

        module.Structs[id.Index] = module.Structs[id.Index] with
        {
            ExportName = ExportNameOf(type) is { } structExport ? module.Intern(structExport) : StringId.None,
        };

        var fields = new List<FieldDecl>();
        if (CTables.PrefixOf(type) is { } carried)
        {
            TypeId table = Map(carried.Table, type.Locations[0]);
            fields.Add(new FieldDecl(module.Intern(CTables.PrefixField), carried.Form == CTableForm.Object ? builder.Pointer(table, TypeFlags.None) : table, IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset));
        }

        foreach (ISymbol member in StoredMembers(type))
        {
            fields.Add(member is IFieldSymbol field ? FieldOf(type, field, layout) : EventField((IEventSymbol)member));
        }

        foreach (IParameterSymbol captured in Primary.Captured(type))
        {
            fields.Add(new FieldDecl(module.Intern(PrimaryConstructors.FieldPrefix + captured.Name), Map(captured.Type, captured.Locations[0]), IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset));
        }

        if (type.Name == ArgumentInfoName && IsReflectionStruct(type))
        {
            TypeId pointer = builder.Pointer(builder.Primitive(TypeKind.Void), TypeFlags.Nullable);
            fields.Add(new FieldDecl(module.Intern(ArgumentConstantField), pointer, IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset));
        }

        if (type.Name == MethodInfoName && IsReflectionStruct(type))
        {
            fields.Add(new FieldDecl(module.Intern(DeclaringTypeField), builder.Primitive(TypeKind.ComptimeTypeInfo), IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset));
            fields.Add(new FieldDecl(module.Intern(MethodIndexField), builder.Primitive(TypeKind.I32), IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset));
        }

        builder.DefineFields(id, fields);
        module.Structs[id.Index] = module.Structs[id.Index] with { Attributes = builder.ExtendAttributes(module.Structs[id.Index].Attributes, AttributesOf(type)) };
        foreach (AttributeData attribute in type.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() == FlexibleAttributeType
                && attribute.ConstructorArguments is [{ Value: string member }, { Value: ITypeSymbol element }])
            {
                module.Structs[id.Index] = module.Structs[id.Index] with
                {
                    Attributes = builder.ExtendAttributes(
                        module.Structs[id.Index].Attributes,
                        [(IrTypes.FlexibleAttribute, TypeId.None, [(null, builder.TextConstant(member)), (null, builder.TypeConstant(Map(element, Location.None)))])]),
                };
            }
        }

        module.Structs[id.Index] = module.Structs[id.Index] with { Declaring = DeclaringOf(type, true) };
        StructDefined(type, id);
        return id;
    }

    private StructId HandleStruct(INamedTypeSymbol type, Location location)
    {
        Module module = builder.Module;
        StructId id = builder.BeginStruct(
            KeyFor(type),
            type.ToDisplayString(_nameFormat),
            SourceSpan.None,
            Origin.FromSource(module.Intern(Language)),
            StructLayoutKind.C,
            0,
            HandleSize,
            []);
        _structs.Add(type, id);
        module.Structs[id.Index] = module.Structs[id.Index] with { Namespace = NamespaceOf(type) };
        builder.SetStructTypeParams(id, [.. type.TypeParameters.Select(parameter => parameter.Name)]);
        TypeId slot = builder.Pointer(Map(type.TypeParameters[0], location), TypeFlags.Nullable | TypeFlags.Many);
        builder.DefineFields(id,
        [
            new FieldDecl(module.Intern("slot"), slot, IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset),
            new FieldDecl(module.Intern("generation"), builder.Primitive(TypeKind.U64), IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset),
        ]);
        StructDefined(type, id);
        return id;
    }

    public InterfaceId InterfaceOf(INamedTypeSymbol type, Location location)
    {
        type = type.OriginalDefinition;
        if (_interfaces.TryGetValue(type, out InterfaceId existing))
        {
            return existing;
        }

        InterfaceId id = builder.DeclareInterface(
            KeyFor(type),
            type.ToDisplayString(_nameFormat),
            spanOf(type.Locations.FirstOrDefault() ?? Location.None),
            [.. type.TypeParameters.Select(parameter => parameter.Name)]);
        _interfaces.Add(type, id);
        builder.Module.Interfaces[id.Index] = builder.Module.Interfaces[id.Index] with { Namespace = NamespaceOf(type), Partial = IsPartial(type), Thin = CTables.Of(type) is { CarriesPrefix: true } };
        builder.Module.Interfaces[id.Index] = builder.Module.Interfaces[id.Index] with { Declaring = DeclaringOf(type, false) };
        if (!type.Interfaces.IsEmpty)
        {
            builder.DefineInterfaceBases(id, [.. type.Interfaces.Select(contract => InterfaceType(contract, location))]);
        }

        var methods = new List<InterfaceMethod>();
        var defaults = new List<(int Index, IMethodSymbol Method)>();
        foreach (IMethodSymbol method in type.GetMembers().OfType<IMethodSymbol>())
        {
            if (!IsContractMember(method))
            {
                continue;
            }

            if (method.IsGenericMethod)
            {
                throw new UnsupportedConstructException("a generic interface method is not supported yet", location);
            }

            var parameters = method.Parameters
                .Select(parameter => new SigParam(ParameterType(parameter, location), ModeOf(parameter.RefKind)))
                .ToList();
            SigId sig = builder.Signature(CallConv.Default, parameters, ReferenceType(Map(method.ReturnType, location), method.RefKind), false, ModeOf(method.RefKind));
            if (HasDefaultBody(method))
            {
                defaults.Add((methods.Count, method));
            }

            methods.Add(new InterfaceMethod(builder.Module.Intern(method.Name), method.IsStatic, sig, FunctionId.None));
        }

        builder.DefineInterfaceMethods(id, methods);
        int first = builder.Module.Interfaces[id.Index].Methods.Start;
        foreach ((int index, IMethodSymbol method) in defaults)
        {
            builder.Module.InterfaceMethods[first + index] = builder.Module.InterfaceMethods[first + index] with { Default = DefaultOf(method) };
        }

        return id;
    }

    public TypeId InterfaceType(INamedTypeSymbol contract, Location location) =>
        builder.InterfaceType(InterfaceOf(contract, location), [.. contract.TypeArguments.Select(argument => Map(argument, location))]);

    public SigId DelegateSignature(INamedTypeSymbol delegateType, Location location)
    {
        IMethodSymbol invoke = delegateType.DelegateInvokeMethod!;
        var parameters = invoke.Parameters
            .Select(parameter => new SigParam(ParameterType(parameter, location), ModeOf(parameter.RefKind)))
            .ToList();
        return builder.Signature(CallConv.Default, parameters, ReferenceType(Map(invoke.ReturnType, location), invoke.RefKind), false, ModeOf(invoke.RefKind));
    }

    public static CallConv ConventionOf(IMethodSymbol signature)
    {
        foreach (INamedTypeSymbol convention in signature.UnmanagedCallingConventionTypes)
        {
            switch (convention.Name)
            {
                case "CallConvCdecl":
                    return CallConv.Cdecl;
                case "CallConvStdcall":
                    return CallConv.Stdcall;
                case "CallConvFastcall":
                    return CallConv.Fastcall;
                case "CallConvThiscall":
                    return CallConv.Thiscall;
            }
        }

        return CallConv.Default;
    }

    public static bool IsUnion(ITypeSymbol? type) =>
        type is INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Interface } contract
        && contract.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == "CDelta.UnionAttribute");

    public UnionId UnionOf(INamedTypeSymbol contract, Location location)
    {
        contract = contract.OriginalDefinition;
        if (_unions.TryGetValue(contract, out UnionId existing))
        {
            return existing;
        }

        UnionId id = builder.DeclareUnion(
            KeyFor(contract),
            contract.ToDisplayString(_nameFormat),
            spanOf(contract.Locations.FirstOrDefault() ?? Location.None),
            InterfaceType(contract, location));
        _unions.Add(contract, id);
        builder.Module.Unions[id.Index] = builder.Module.Unions[id.Index] with { Namespace = NamespaceOf(contract), Declaring = DeclaringOf(contract, false) };
        builder.DefineUnionMembers(id, [.. ImplementersOf(contract).Select(member => Map(member, location))]);
        return id;
    }

    public int UnionMemberIndex(INamedTypeSymbol contract, ITypeSymbol member, Location location)
    {
        UnionDecl declaration = builder.Module.Unions[UnionOf(contract, location).Index];
        TypeId type = Map(member, location);
        for (int i = 0; i < declaration.Members.Count; i++)
        {
            if (builder.Module.UnionMembers[declaration.Members.Start + i] == type)
            {
                return i;
            }
        }

        return -1;
    }

    public (List<int> Members, int Count) UnionMembersWhere(INamedTypeSymbol contract, Func<INamedTypeSymbol, bool> matches, Location location)
    {
        UnionOf(contract, location);
        IReadOnlyList<INamedTypeSymbol> members = ImplementersOf(contract.OriginalDefinition);
        return ([.. Enumerable.Range(0, members.Count).Where(i => matches(members[i]))], members.Count);
    }

    public static bool HasDefaultBody(IMethodSymbol method) => !method.IsStatic && !method.IsAbstract;

    public static bool IsContractMember(IMethodSymbol member) =>
        member.MethodKind is MethodKind.Ordinary or MethodKind.PropertyGet or MethodKind.PropertySet or MethodKind.UserDefinedOperator
            or MethodKind.EventAdd or MethodKind.EventRemove;

    private static IEnumerable<ISymbol> StoredMembers(INamedTypeSymbol type) =>
        type.GetMembers().Where(member => member is IFieldSymbol field ? IsStored(field) : member is IEventSymbol { IsStatic: false } declared && Events.IsFieldLike(declared));

    private FieldDecl EventField(IEventSymbol declared) =>
        new(builder.Module.Intern(declared.Name), Map(declared.Type, declared.Locations[0]), IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset);

    private static bool IsStored(IFieldSymbol field) =>
        !field.IsStatic && !field.IsConst && (!field.IsImplicitlyDeclared || field.AssociatedSymbol is IPropertySymbol);

    public static IFieldSymbol? BackingFieldOf(IPropertySymbol property) =>
        property.ContainingType.GetMembers().OfType<IFieldSymbol>()
            .FirstOrDefault(field => SymbolEqualityComparer.Default.Equals(field.AssociatedSymbol, property));

    public static int ContractMethodIndex(INamedTypeSymbol receiver, IMethodSymbol method)
    {
        int index = 0;
        var seen = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        bool Visit(INamedTypeSymbol contract)
        {
            if (!seen.Add(contract))
            {
                return false;
            }

            foreach (INamedTypeSymbol baseContract in contract.Interfaces)
            {
                if (Visit(baseContract))
                {
                    return true;
                }
            }

            foreach (IMethodSymbol member in contract.OriginalDefinition.GetMembers().OfType<IMethodSymbol>().Where(IsContractMember))
            {
                if (SymbolEqualityComparer.Default.Equals(member, method.OriginalDefinition))
                {
                    return true;
                }

                index++;
            }

            return false;
        }

        if (!Visit(receiver))
        {
            throw new InvalidOperationException("a method is not a member of its interface");
        }

        return index;
    }

    public StructId TupleOf(INamedTypeSymbol tuple, Location location)
    {
        var elements = new List<TypeId>();
        foreach (IFieldSymbol element in tuple.TupleElements)
        {
            elements.Add(Map(element.Type, location));
        }

        Module module = builder.Module;
        string key = "tuple<" + string.Join(",", elements.Select(e => IrPrinter.TypeText(module, e))) + ">";
        if (module.StructsByKey.TryGetValue(key, out StructId existing))
        {
            return existing;
        }

        var fields = new List<FieldDecl>();
        for (int i = 0; i < elements.Count; i++)
        {
            fields.Add(new FieldDecl(module.Intern("Item" + (i + 1)), elements[i], IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset));
        }

        return builder.DeclareStruct(key, key, SourceSpan.None, Origin.FromSource(module.Intern(Language)), fields, StructLayoutKind.C, 0, 0, []);
    }

    public StructId RangeEnumeratorStruct()
    {
        Module module = builder.Module;
        const string key = "range.enumerator";
        if (module.StructsByKey.TryGetValue(key, out StructId existing))
        {
            return existing;
        }

        TypeId i32 = builder.Primitive(TypeKind.I32);
        var fields = new List<FieldDecl>
        {
            new(module.Intern("Current"), i32, IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset),
            new(module.Intern("End"), i32, IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset),
        };
        return builder.DeclareStruct(key, key, SourceSpan.None, Origin.FromSource(module.Intern(Language)), fields, StructLayoutKind.C, 0, 0, []);
    }

    public static bool IsString(ITypeSymbol? type) => type?.SpecialType == SpecialType.System_String;

    public static bool IsRuneEnumerator(ITypeSymbol? type) =>
        type is { Name: "StringRuneEnumerator", ContainingNamespace: { Name: "Text", ContainingNamespace.Name: "System" } };

    public TypeId TextType() => builder.SliceOf(builder.Primitive(TypeKind.U8), true, true);

    public StructId RuneStruct()
    {
        Module module = builder.Module;
        const string key = Module.CorelibPackage + Module.PackageSeparator + "System.Text.Rune";
        if (module.StructsByKey.TryGetValue(key, out StructId existing))
        {
            return existing;
        }

        var fields = new List<FieldDecl>
        {
            new(module.Intern("Value"), builder.Primitive(TypeKind.I32), IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset),
        };
        return builder.DeclareStruct(key, key, SourceSpan.None, Origin.FromSource(module.Intern(Language)), fields, StructLayoutKind.C, 0, 0, []);
    }

    public StructId StringEnumeratorStruct()
    {
        Module module = builder.Module;
        const string key = "string.enumerator";
        if (module.StructsByKey.TryGetValue(key, out StructId existing))
        {
            return existing;
        }

        TypeId i32 = builder.Primitive(TypeKind.I32);
        var fields = new List<FieldDecl>
        {
            new(module.Intern("Items"), TextType(), IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset),
            new(module.Intern("Offset"), i32, IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset),
            new(module.Intern("Scalar"), i32, IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset),
        };
        return builder.DeclareStruct(key, key, SourceSpan.None, Origin.FromSource(module.Intern(Language)), fields, StructLayoutKind.C, 0, 0, []);
    }

    public StructId EnumeratorOf(INamedTypeSymbol span, Location location) => EnumeratorOf(Map(span, location));

    public StructId EnumeratorOf(TypeId sliceType)
    {
        Module module = builder.Module;
        string key = "enumerator<" + IrPrinter.TypeText(module, sliceType) + ">";
        if (module.StructsByKey.TryGetValue(key, out StructId existing))
        {
            return existing;
        }

        var fields = new List<FieldDecl>
        {
            new(module.Intern("Items"), sliceType, IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset),
            new(module.Intern("Index"), builder.Primitive(TypeKind.I32), IdRange.Empty, FieldDecl.NoBits, FieldDecl.NoOffset, FieldDecl.NoBitOffset),
        };
        return builder.DeclareStruct(key, key, SourceSpan.None, Origin.FromSource(module.Intern(Language)), fields, StructLayoutKind.C, 0, 0, []);
    }

    public EnumId EnumOf(INamedTypeSymbol type, Location location)
    {
        if (_enums.TryGetValue(type, out EnumId existing))
        {
            return existing;
        }

        if (ImportedOf(type) is { } copier)
        {
            EnumId copied = copier.EnumNamed(CSharpFrontend.CNameOf(type))
                ?? throw new UnsupportedConstructException("the type " + CSharpFrontend.CNameOf(type) + " is not in the declarations read from its headers", location);
            _enums.Add(type, copied);
            builder.Module.Enums[copied.Index] = builder.Module.Enums[copied.Index] with { Namespace = NamespaceOf(type), Declaring = DeclaringOf(type, false) };
            return copied;
        }

        bool source = type.Locations.Any(l => l.IsInSource);
        bool exhaustive = source && !type.GetAttributes().Any(a =>
            a.AttributeClass?.ToDisplayString() is "System.FlagsAttribute" or "CDelta.NonExhaustiveAttribute");
        var members = new List<(string Name, Int128 Value)>();
        foreach (IFieldSymbol field in type.GetMembers().OfType<IFieldSymbol>())
        {
            if (field.IsConst && field.ConstantValue is not null)
            {
                members.Add((field.Name, ToInt128(field.ConstantValue)));
            }
        }

        TypeId underlying = Map(type.EnumUnderlyingType!, location);
        EnumId id = builder.DeclareEnum(
            KeyFor(type),
            type.ToDisplayString(_nameFormat),
            spanOf(type.Locations.FirstOrDefault() ?? Location.None),
            OriginOf(type),
            underlying,
            exhaustive,
            members);
        if (DocOf(type) is { } enumDoc && ExportNameOf(type) is not null)
        {
            builder.AddDoc(id, enumDoc);
        }

        if (ExportNameOf(type) is { } enumExport)
        {
            builder.Module.Enums[id.Index] = builder.Module.Enums[id.Index] with { ExportName = builder.Module.Intern(enumExport) };
        }

        _enums.Add(type, id);
        builder.Module.Enums[id.Index] = builder.Module.Enums[id.Index] with { Namespace = NamespaceOf(type), Partial = IsPartial(type), Declaring = DeclaringOf(type, false) };
        if (type.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.FlagsAttribute"))
        {
            builder.Module.Enums[id.Index] = builder.Module.Enums[id.Index] with { Attributes = builder.ExtendAttributes(builder.Module.Enums[id.Index].Attributes, [(IrTypes.FlagsAttribute, TypeId.None, [])]) };
        }

        int position = builder.Module.Enums[id.Index].Members.Start;
        foreach (IFieldSymbol field in type.GetMembers().OfType<IFieldSymbol>().Where(field => field.IsConst && field.ConstantValue is not null))
        {
            IdRange attributes = builder.ExtendAttributes(IdRange.Empty, AttributesOf(field));
            builder.Module.EnumMembers[position] = builder.Module.EnumMembers[position] with { Attributes = attributes };
            position++;
        }

        builder.Module.Enums[id.Index] = builder.Module.Enums[id.Index] with { Attributes = builder.ExtendAttributes(builder.Module.Enums[id.Index].Attributes, AttributesOf(type)) };
        return id;
    }

    public static Int128 ToInt128(object value) => value switch
    {
        sbyte v => v,
        byte v => v,
        short v => v,
        ushort v => v,
        int v => v,
        uint v => v,
        long v => v,
        ulong v => v,
        char v => v,
        _ => throw new ArgumentException("not an integer constant"),
    };

    public int PrimaryFieldIndex(INamedTypeSymbol type, IParameterSymbol parameter)
    {
        int position = Primary.IndexOf(type, parameter);
        if (position < 0)
        {
            return -1;
        }

        int declared = CTables.PrefixOf(type) is null ? 0 : 1;
        declared += StoredMembers(type.OriginalDefinition).Count();
        return declared + position;
    }

    public static MemberVisibility VisibilityOf(Accessibility accessibility) => accessibility switch
    {
        Accessibility.Private or Accessibility.Protected or Accessibility.ProtectedAndInternal => MemberVisibility.Private,
        Accessibility.Internal or Accessibility.ProtectedOrInternal => MemberVisibility.Internal,
        _ => MemberVisibility.Public,
    };

    /// <summary>The visibility of each field of the struct made for <paramref name="type"/>; a field past the end is public.</summary>
    public IEnumerable<MemberVisibility> FieldVisibilities(INamedTypeSymbol type)
    {
        if (type.IsTupleType)
        {
            return [];
        }

        INamedTypeSymbol declared = type.OriginalDefinition;
        return
        [
            .. Enumerable.Repeat(MemberVisibility.Public, CTables.PrefixOf(type) is null ? 0 : 1),
            .. declared.GetMembers().OfType<IFieldSymbol>().Where(IsStored)
                .Select(field => field.AssociatedSymbol is null ? VisibilityOf(field.DeclaredAccessibility) : MemberVisibility.Private),
            .. Primary.Captured(declared).Select(_ => MemberVisibility.Private),
        ];
    }

    public int FieldIndex(INamedTypeSymbol type, IFieldSymbol field)
    {
        if (type.IsTupleType)
        {
            for (int i = 0; i < type.TupleElements.Length; i++)
            {
                if (SymbolEqualityComparer.Default.Equals(type.TupleElements[i], field)
                    || SymbolEqualityComparer.Default.Equals(type.TupleElements[i].CorrespondingTupleField, field.CorrespondingTupleField ?? field))
                {
                    return i;
                }
            }

            throw new InvalidOperationException("a field is not an element of its tuple");
        }

        return StoredIndex(type, field.OriginalDefinition);
    }

    public int EventFieldIndex(INamedTypeSymbol type, IEventSymbol declared) => StoredIndex(type, declared.OriginalDefinition);

    private static int StoredIndex(INamedTypeSymbol type, ISymbol member)
    {
        int index = CTables.PrefixOf(type) is null ? 0 : 1;
        foreach (ISymbol candidate in StoredMembers(type.OriginalDefinition))
        {
            if (SymbolEqualityComparer.Default.Equals(candidate, member))
            {
                return index;
            }

            index++;
        }

        throw new InvalidOperationException("a field is not a member of its struct");
    }

    public static bool IsSpan(ITypeSymbol? type) => type?.OriginalDefinition.ToDisplayString() == "System.Span<T>";

    public static bool IsReadOnlySpan(ITypeSymbol? type) => type?.OriginalDefinition.ToDisplayString() == "System.ReadOnlySpan<T>";

    public static bool IsSpanLike(ITypeSymbol? type) => IsSpan(type) || IsReadOnlySpan(type);

    public static bool IsCLong(ITypeSymbol? type) =>
        type is INamedTypeSymbol { Name: "CLong" or "CULong", ContainingNamespace: { Name: "InteropServices" } };

    public static bool IsNullable(ITypeSymbol? type) => type?.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;

    private static bool IsVoidStruct(ITypeSymbol type) =>
        type is INamedTypeSymbol { Name: "Void", ContainingNamespace: { Name: "System" or "CDelta", ContainingNamespace.IsGlobalNamespace: true } };

    public static bool IsErrorEnum(ITypeSymbol? type) =>
        type switch
        {
            ITypeParameterSymbol parameter => parameter.ConstraintTypes.Any(constraint => constraint.SpecialType == SpecialType.System_Enum),
            _ => type?.TypeKind == Microsoft.CodeAnalysis.TypeKind.Enum,
        };

    public TypeId ErrorSetOf(ITypeSymbol enumeration) =>
        enumeration is ITypeParameterSymbol
            ? builder.ErrorSetOf(Map(enumeration, Location.None))
            : builder.ErrorSetOf(((INamedTypeSymbol)enumeration).GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue).Select(f => f.Name));

    public static bool IsTypeInfo(ITypeSymbol? type) => type is INamedTypeSymbol { Name: "TypeInfo", ContainingNamespace.Name: "CDelta", ContainingType: null };

    public static TypeKind? CorelibNumberKind(ITypeSymbol type) =>
        type is INamedTypeSymbol { ContainingType: null, ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true }, Locations: var locations }
        && !locations.Any(location => location.IsInSource)
            ? type.Name switch
            {
                "Int128" => TypeKind.I128,
                "UInt128" => TypeKind.U128,
                "Half" => TypeKind.F16,
                _ => null,
            }
            : null;

    public static TypeKind? WideKind(ITypeSymbol type) =>
        CorelibNumberKind(type) is { } kind && kind != TypeKind.F16 ? kind : null;

    public TypeId Map(ITypeSymbol type, Location location)
    {
        if (IsTypeInfo(type))
        {
            return builder.Primitive(TypeKind.ComptimeTypeInfo);
        }

        if (CorelibNumberKind(type) is { } number)
        {
            return builder.Primitive(number);
        }

        if (type is INamedTypeSymbol { Name: "Type", ContainingType: null, ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } })
        {
            return builder.Primitive(TypeKind.ComptimeType);
        }

        switch (type)
        {
            case IErrorTypeSymbol unresolved when HookView:
                return builder.Unknown(unresolved.Name);
            case ITypeParameterSymbol parameter:
                return builder.ParamType(parameter.Name);
            case IFunctionPointerTypeSymbol function:
                var parameters = function.Signature.Parameters
                    .Select(parameter => new SigParam(ParameterType(parameter, location), ModeOf(parameter.RefKind)))
                    .ToList();
                return builder.FunctionPointer(builder.Signature(
                    ConventionOf(function.Signature),
                    parameters,
                    ReferenceType(Map(function.Signature.ReturnType, location), function.Signature.RefKind),
                    false));
            case IPointerTypeSymbol pointer:
                TypeId element = pointer.PointedAtType.SpecialType == SpecialType.System_Void
                    ? builder.Primitive(TypeKind.Void)
                    : Map(pointer.PointedAtType, location);
                return builder.Pointer(element, TypeFlags.Nullable | TypeFlags.Many);
            case INamedTypeSymbol { IsTupleType: true } tuple:
                return builder.StructType(TupleOf(tuple, location));
            case INamedTypeSymbol { SpecialType: SpecialType.System_String }:
                return TextType();
            case INamedTypeSymbol runeEnumerator when IsRuneEnumerator(runeEnumerator):
                return builder.StructType(StringEnumeratorStruct());
            case INamedTypeSymbol { Name: "Rune", ContainingNamespace: { Name: "Text", ContainingNamespace.Name: "System" } }:
                return builder.StructType(RuneStruct());
            case INamedTypeSymbol { Name: "RangeEnumerator", ContainingNamespace: { Name: "System", ContainingNamespace.IsGlobalNamespace: true } }:
                return builder.StructType(RangeEnumeratorStruct());
            case INamedTypeSymbol { Name: "Enumerator", ContainingType: { } enumerated } when IsSpanLike(enumerated):
                return builder.StructType(EnumeratorOf(enumerated, location));
            case INamedTypeSymbol spanType when IsSpan(spanType) || IsReadOnlySpan(spanType):
                return builder.SliceOf(Map(spanType.TypeArguments[0], location), IsReadOnlySpan(spanType));
            case INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable:
                return builder.OptionalOf(Map(nullable.TypeArguments[0], location));
            case INamedTypeSymbol { Name: "Result", ContainingNamespace: { Name: "CDelta", ContainingNamespace.IsGlobalNamespace: true } } result:
                TypeId payload = result.TypeArguments.Length == 0 || IsVoidStruct(result.TypeArguments[0])
                    ? builder.Primitive(TypeKind.Void)
                    : Map(result.TypeArguments[0], location);
                TypeId error = result.TypeArguments.Length == 2 ? ErrorSetOf(result.TypeArguments[1]) : builder.AnyError();
                return builder.ResultOf(payload, error);
            case INamedTypeSymbol { Name: "Error", ContainingNamespace: { Name: "CDelta", ContainingNamespace.IsGlobalNamespace: true } }:
                return builder.AnyError();
            case INamedTypeSymbol { Name: "CLong", ContainingNamespace.Name: "InteropServices" }:
                return builder.Primitive(TypeKind.CLong);
            case INamedTypeSymbol { Name: "CULong", ContainingNamespace.Name: "InteropServices" }:
                return builder.Primitive(TypeKind.CULong);
            case INamedTypeSymbol named when IsVoidStruct(named):
                return builder.Primitive(TypeKind.Void);
            case INamedTypeSymbol opaque when IsOpaque(opaque):
                return OpaqueOf(opaque, location);
            case INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct, SpecialType: SpecialType.None } named:
                return builder.StructType(StructOf(named, location), [.. AllTypeArguments(named).Select(argument => Map(argument, location))]);
            case INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Enum } enumeration:
                return builder.EnumType(EnumOf(enumeration, location));
            case INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Delegate } delegateType:
                return builder.ClosureType(DelegateSignature(delegateType, location));
            case INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Interface } union when IsUnion(union):
                return builder.UnionType(UnionOf(union, location));
            case INamedTypeSymbol { TypeKind: Microsoft.CodeAnalysis.TypeKind.Interface } contract:
                return builder.DynOf(InterfaceType(contract, location));
        }

        TypeKind? kind = type.SpecialType switch
        {
            SpecialType.System_Void => TypeKind.Void,
            SpecialType.System_Boolean => TypeKind.Bool,
            SpecialType.System_SByte => TypeKind.I8,
            SpecialType.System_Byte => TypeKind.U8,
            SpecialType.System_Int16 => TypeKind.I16,
            SpecialType.System_UInt16 => TypeKind.U16,
            SpecialType.System_Char => TypeKind.U16,
            SpecialType.System_Int32 => TypeKind.I32,
            SpecialType.System_UInt32 => TypeKind.U32,
            SpecialType.System_Int64 => TypeKind.I64,
            SpecialType.System_UInt64 => TypeKind.U64,
            SpecialType.System_IntPtr => TypeKind.ISize,
            SpecialType.System_UIntPtr => TypeKind.USize,
            SpecialType.System_Single => TypeKind.F32,
            SpecialType.System_Double => TypeKind.F64,
            _ => null,
        };
        if (kind is null)
        {
            throw new UnsupportedConstructException("the type " + type.ToDisplayString() + " is not supported yet", location);
        }

        return builder.Primitive(kind.Value);
    }

    public TypeId ParameterType(IParameterSymbol parameter, Location location) =>
        ReferenceType(Map(parameter.Type, location), parameter.RefKind);

    public TypeId ReferenceType(TypeId target, RefKind kind) => kind switch
    {
        RefKind.None => target,
        RefKind.Ref or RefKind.Out => builder.Pointer(target, TypeFlags.None),
        _ => builder.Pointer(target, TypeFlags.Const),
    };

    public static ParamMode ModeOf(RefKind kind) => kind switch
    {
        RefKind.None => ParamMode.Value,
        RefKind.Ref => ParamMode.Ref,
        RefKind.Out => ParamMode.Out,
        _ => ParamMode.RefReadonly,
    };

    private FieldDecl FieldOf(INamedTypeSymbol owner, IFieldSymbol field, StructLayoutKind layout)
    {
        Location location = field.Locations.FirstOrDefault() ?? Location.None;
        TypeId type;
        if (field.IsFixedSizeBuffer)
        {
            type = builder.ArrayOf(Map(((IPointerTypeSymbol)field.Type).PointedAtType, location), field.FixedSize);
        }
        else if (FixedArrays.HoldsElements(field))
        {
            int count = FixedArrays.LengthOf(field, ModelOf);
            type = count >= 0
                ? builder.ArrayOf(Map(((IArrayTypeSymbol)field.Type).ElementType, location), count)
                : throw new UnsupportedConstructException("an array field is initialized with a constant length", location);
        }
        else
        {
            type = ReferenceType(Map(field.Type, location), field.RefKind);
        }

        int width = FieldDecl.NoBits;
        int offset = FieldDecl.NoOffset;
        foreach (AttributeData attribute in field.GetAttributes())
        {
            string? name = attribute.AttributeClass?.ToDisplayString();
            if (name == "CDelta.BitsAttribute" && attribute.ConstructorArguments[0].Value is int bits)
            {
                width = bits;
            }
            else if (name == "System.Runtime.InteropServices.FieldOffsetAttribute" && attribute.ConstructorArguments[0].Value is int declared)
            {
                offset = declared;
            }
        }

        if (layout == StructLayoutKind.Explicit && offset == FieldDecl.NoOffset)
        {
            throw new UnsupportedConstructException("a field of an explicit layout needs [FieldOffset]", location);
        }

        return new FieldDecl(builder.Module.Intern((field.AssociatedSymbol ?? field).Name), type, builder.AddAttributes(AttributesOf(field)), width, offset, FieldDecl.NoBitOffset, Span: field.Locations.Any(item => item.IsInSource) ? spanOf(location) : null);
    }

    public static string? DocOf(ISymbol symbol)
    {
        string xml = symbol.GetDocumentationCommentXml(expandIncludes: false) ?? string.Empty;
        if (xml.Length == 0)
        {
            return null;
        }

        try
        {
            string? summary = System.Xml.Linq.XDocument.Parse(xml).Descendants("summary").FirstOrDefault()?.Value;
            if (summary is null)
            {
                return null;
            }

            string[] lines = [.. summary.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select(line => line.Trim())];
            string text = string.Join("\n", lines.SkipWhile(line => line.Length == 0).Reverse().SkipWhile(line => line.Length == 0).Reverse());
            return text.Length == 0 ? null : text;
        }
        catch (System.Xml.XmlException)
        {
            return null;
        }
    }

    public static string? ExportNameOf(ISymbol symbol) =>
        symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "CDelta.ExportAttribute") is { } export
            ? export.ConstructorArguments is [{ Value: string given }] ? given : symbol.Name
            : null;

    private static (StructLayoutKind Layout, int Pack, int MinSize) LayoutOf(INamedTypeSymbol type)
    {
        foreach (AttributeData attribute in type.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() != "System.Runtime.InteropServices.StructLayoutAttribute")
            {
                continue;
            }

            int kind = attribute.ConstructorArguments.Length > 0 && attribute.ConstructorArguments[0].Value is int declared ? declared : SequentialLayout;
            int pack = 0;
            int size = 0;
            foreach (KeyValuePair<string, TypedConstant> named in attribute.NamedArguments)
            {
                if (named.Key == "Pack" && named.Value.Value is int p)
                {
                    pack = p;
                }
                else if (named.Key == "Size" && named.Value.Value is int s)
                {
                    size = s;
                }
            }

            StructLayoutKind layout = kind switch
            {
                ExplicitLayout => StructLayoutKind.Explicit,
                AutoLayout => StructLayoutKind.Auto,
                _ => pack > 0 ? StructLayoutKind.Packed : StructLayoutKind.C,
            };
            return (layout, pack, size);
        }

        return (StructLayoutKind.C, 0, 0);
    }
}
