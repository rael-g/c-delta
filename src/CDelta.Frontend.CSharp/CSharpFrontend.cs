using System.Collections.Immutable;
using CDelta.Ir;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Text;
using DiagnosticBag = CDelta.Diagnostics.DiagnosticBag;
using DiagnosticCode = CDelta.Diagnostics.DiagnosticCode;
using GeneratedFiles = CDelta.Diagnostics.GeneratedFiles;
using Note = CDelta.Diagnostics.Note;
using TypeKind = CDelta.Ir.TypeKind;

namespace CDelta.Frontend.CSharp;

public sealed partial class CSharpFrontend : IBodyProvider
{
    private const string OperatorPrefix = "op_";
    private const string CheckedOperatorPrefix = "op_Checked";
    private const string Language = "csharp";
    private const string EntryPointAttribute = "cdelta.EntryPoint";
    private const string PanicHandlerAttribute = "cdelta.PanicHandler";
    private const string TestRootAttribute = "cdelta.Test";
    private const string PanicsProperty = "Panics";
    private const string TestType = "CDelta.TestAttribute";
    private const string TestScopeType = "Std.TestScope";
    private static readonly (string Name, string Role)[] _testScopeRoles =
    [
        ("Begin", "cdelta.TestSetUp"),
        ("End", "cdelta.TestTearDown"),
    ];
    private const string ExportAttribute = "cdelta.Export";
    private const string ExportType = "CDelta.ExportAttribute";
    private const string InterruptType = "CDelta.InterruptAttribute";
    private const string WeakType = "CDelta.WeakAttribute";
    private const string SectionType = "CDelta.SectionAttribute";
    private const string PanicHandlerType = "CDelta.PanicHandlerAttribute";
    private const string MainName = "Main";

    private static readonly SymbolDisplayFormat _typeFormat = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces);

    private readonly CSharpCompilation _compilation;
    private readonly List<CSharpCompilation> _compilations = [];
    private readonly Dictionary<IAssemblySymbol, string> _packages = new(SymbolEqualityComparer.Default);
    private readonly DiagnosticBag _diagnostics;
    private readonly Dictionary<IMethodSymbol, FunctionId> _functions = new(SymbolEqualityComparer.Default);
    private const string InitializerKeySuffix = "/init";
    private readonly List<IMethodSymbol> _symbols = [];
    private readonly Dictionary<int, IFieldSymbol> _initializers = [];
    private readonly HashSet<IMethodSymbol> _unsizedReturns = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<int, ComptimeRegion> _regions = [];
    private readonly Dictionary<IFieldSymbol, GlobalId> _globals = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<IPropertySymbol, GlobalId> _importedArrays = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<IMethodSymbol, Location> _bodilessReferences = new(SymbolEqualityComparer.Default);
    private readonly Dictionary<string, SourceId> _sourceIds = [];
    private readonly TypeMapper _types;

    private CSharpFrontend(CSharpCompilation compilation, ModuleBuilder builder, DiagnosticBag diagnostics)
    {
        _compilation = compilation;
        Builder = builder;
        _diagnostics = diagnostics;
        Primitives = new PrimitiveImpls(this);
        Records = new RecordMembers(this);
        Events = new Events(this);
        Closures = new ClosureFunctions(this);
        _types = new TypeMapper(builder, location => SpanOf(location)) { KeyFor = KeyFor, ImportIdOf = ImportIdOf, ImportedOf = ImportedOf, StructDefined = QueueImpls, ImplementersOf = ImplementersOf, DefaultOf = Declare, ModelOf = ModelOf, Primary = new PrimaryConstructors(ModelOf) };
    }

    private readonly Dictionary<string, DeclarationCopier> _copiers = [];

    /// <summary>The declarations the C frontend read for each package's imports, by package name; a symbol of a generated stub takes its IR declaration from them.</summary>
    public IReadOnlyDictionary<string, Module>? ImportedDeclarations { get; set; }

    internal DeclarationCopier? ImportedOf(ISymbol symbol)
    {
        if (ImportedDeclarations is null
            || (symbol.Locations.FirstOrDefault()?.SourceTree?.FilePath.EndsWith(SourceFiles.StubSuffix, StringComparison.Ordinal) ?? false) is false)
        {
            return null;
        }

        INamedTypeSymbol? owner = symbol is INamedTypeSymbol type ? type.ContainingType : symbol.ContainingType;
        int import = ImportIdOf(owner);
        if (import < 0)
        {
            return null;
        }

        IAssemblySymbol? assembly = symbol.ContainingAssembly;
        bool dependency = assembly is not null && _packages.ContainsKey(assembly);
        string package = dependency ? _packages[assembly!] : Module.Name;
        if (!ImportedDeclarations.TryGetValue(package, out Module? source))
        {
            return null;
        }

        if (!_copiers.TryGetValue(package, out DeclarationCopier? copier))
        {
            copier = new DeclarationCopier(source, Module, dependency ? package : string.Empty, _ => ReserveSymbol());
            _copiers.Add(package, copier);
        }

        copier.ImportId = import;
        return copier;
    }

    public ModuleBuilder Builder { get; }

    public Module Module => Builder.Module;

    public IReadOnlyList<string> BindingErrors { get; private init; } = [];

    private ImmutableArray<Microsoft.CodeAnalysis.Diagnostic> Reported { get; init; } = [];

    /// <summary>The errors and warnings of the C# binding of the package, one line each, in order.</summary>
    public (IReadOnlyList<string> Lines, bool Failed) Report(IReadOnlyCollection<string> silenced, IReadOnlyCollection<string> promoted)
    {
        var lines = new List<string>();
        bool failed = BindingErrors.Count > 0;
        foreach (Microsoft.CodeAnalysis.Diagnostic diagnostic in Reported)
        {
            bool error = CSharpProject.IsError(diagnostic);
            if (!error && silenced.Contains(diagnostic.Id))
            {
                continue;
            }

            bool raised = error || promoted.Contains(diagnostic.Id);
            failed |= raised;
            lines.Add(CSharpProject.Format(diagnostic, raised));
        }

        return (Reported.IsEmpty ? BindingErrors : lines, failed);
    }

    public IReadOnlyList<string> EmitReference(Stream target)
    {
        EmitResult emitted = _compilation.Emit(target, options: new EmitOptions(metadataOnly: true, includePrivateMembers: false));
        return emitted.Success ? [] : [.. emitted.Diagnostics.Where(item => item.Severity == DiagnosticSeverity.Error).Select(item => item.ToString())];
    }

    public static CSharpFrontend Create(
        IReadOnlyList<SourceInput> sources,
        string corelibPath,
        string packageName,
        IReadOnlyList<string> preprocessorSymbols,
        ImmutableArray<DiagnosticAnalyzer> analyzers,
        DiagnosticBag diagnostics,
        IReadOnlyList<SourcePackage>? dependencies = null) =>
        new CSharpProject(sources, corelibPath, packageName, preprocessorSymbols, analyzers, dependencies).Bind(diagnostics);

    internal static CSharpFrontend Over(
        CSharpCompilation compilation,
        IReadOnlyList<CSharpCompilation> compilations,
        IReadOnlyList<string> errors,
        IReadOnlyList<SourceInput> sources,
        IReadOnlyList<SourcePackage> dependencies,
        DiagnosticBag diagnostics,
        ImmutableArray<Microsoft.CodeAnalysis.Diagnostic> reported = default)
    {
        var builder = new ModuleBuilder(new Module(compilation.AssemblyName!));
        var frontend = new CSharpFrontend(compilation, builder, diagnostics)
        {
            BindingErrors = errors,
            Reported = reported.IsDefault ? [] : reported,
        };
        frontend._compilations.AddRange(compilations);
        frontend._compilations.Add(compilation);
        builder.Module.Packages.Add(CDelta.Ir.Module.CorelibPackage);
        for (int i = 0; i < dependencies.Count; i++)
        {
            frontend._packages.Add(compilations[i].Assembly, dependencies[i].Name);
            builder.Module.Packages.Add(dependencies[i].Name);
        }

        foreach (SourceInput source in dependencies.SelectMany(package => package.Sources).Concat(sources))
        {
            frontend._sourceIds[source.FullPath] = builder.AddSource(source.FullPath, source.DisplayPath);
        }

        return frontend;
    }

    internal string KeyFor(ISymbol symbol)
    {
        string id = symbol.GetDocumentationCommentId()![2..];
        if (symbol.ContainingAssembly is not { } assembly)
        {
            return id;
        }

        return assembly.Name == CDelta.Ir.Module.CorelibPackage ? CDelta.Ir.Module.Qualify(CDelta.Ir.Module.CorelibPackage, id)
            : _packages.TryGetValue(assembly, out string? package) ? CDelta.Ir.Module.Qualify(package, id)
            : id;
    }

    internal SemanticModel ModelOf(SyntaxTree tree) =>
        _compilations.First(compilation => compilation.ContainsSyntaxTree(tree)).GetSemanticModel(tree);

    internal bool IsSourceAssembly(IAssemblySymbol assembly) =>
        _compilations.Any(compilation => SymbolEqualityComparer.Default.Equals(compilation.Assembly, assembly));

    public bool DeclareType(string name)
    {
        INamedTypeSymbol? type = _compilations.Select(compilation => compilation.GetTypeByMetadataName(name)).FirstOrDefault(found => found is not null);
        if (type is null || type.TypeKind is not (Microsoft.CodeAnalysis.TypeKind.Struct or Microsoft.CodeAnalysis.TypeKind.Enum))
        {
            return false;
        }

        _types.Map(type, type.Locations.FirstOrDefault() ?? Location.None);
        return true;
    }

    public IReadOnlyList<FunctionId> DeclareRoots(bool tests = false)
    {
        var roots = new List<FunctionId>();
        foreach (IMethodSymbol method in tests ? [] : EntryPointCandidates())
        {
            roots.Add(Declare(method, [EntryPointAttribute]));
        }

        foreach (IMethodSymbol method in tests ? TestCandidates() : [])
        {
            roots.Add(Declare(method, [TestRootAttribute]));
        }

        foreach ((IMethodSymbol method, string role) in tests ? TestScopeMethods() : [])
        {
            roots.Add(Declare(method, [role]));
        }

        foreach (IMethodSymbol method in PanicHandlerCandidates())
        {
            roots.Add(Declare(method, [PanicHandlerAttribute]));
        }

        foreach (IMethodSymbol method in ExportCandidates())
        {
            roots.Add(Declare(method, [ExportAttribute]));
        }

        foreach (INamedTypeSymbol type in TypesOfAssembly().Where(t => TypeMapper.ExportNameOf(t) is not null && t.TypeKind is Microsoft.CodeAnalysis.TypeKind.Struct or Microsoft.CodeAnalysis.TypeKind.Enum))
        {
            _types.Map(type, type.Locations.FirstOrDefault() ?? Location.None);
        }

        foreach (IFieldSymbol field in FieldsOfAssembly().Where(f => f.IsStatic && TypeMapper.ExportNameOf(f) is not null))
        {
            DeclareGlobal(field);
        }

        return roots;
    }

    public FunctionId Declare(IMethodSymbol method) => Declare(method, []);

    internal PrimitiveImpls Primitives { get; }

    private RecordMembers Records { get; }

    internal Events Events { get; }

    internal Compilation Compilation => _compilation;

    internal ClosureFunctions Closures { get; }

    internal string KeyOf(IMethodSymbol method) =>
        method.MethodKind == MethodKind.AnonymousFunction ? Closures.KeyOf(method)
        : IsTopLevelEntry(method) ? TopLevelEntryName : KeyFor(method);

    internal void RegisterSymbol(IMethodSymbol symbol, FunctionId id)
    {
        _functions.Add(symbol, id);
        _symbols.Add(symbol);
    }

    internal void ReserveSymbol() => _symbols.Add(null!);

    internal void Referenced(IMethodSymbol method, Location location)
    {
        if (method.OriginalDefinition.DeclaringSyntaxReferences.IsEmpty)
        {
            _bodilessReferences.TryAdd(method.OriginalDefinition, location);
        }
    }

    public ImmutableArray<TypeId> Interfaces(StructId structure) =>
        _types.SymbolOf(structure) is { } type && type.Locations.Any(location => location.IsInSource)
            ? [.. type.Interfaces.Select(contract => _types.InterfaceType(contract, contract.Locations.FirstOrDefault() ?? Location.None))]
            : [];

    public ImmutableArray<FunctionId> Methods(StructId structure) => DeclaredMethods(_types.SymbolOf(structure), false, true);

    public ImmutableArray<FunctionId> Methods(InterfaceId contract) => DeclaredMethods(_types.SymbolOf(contract), false, false);

    public ImmutableArray<FunctionId> GenericMethods(StructId structure) => DeclaredMethods(_types.SymbolOf(structure), true, true);

    public ImmutableArray<FunctionId> Constructors(StructId structure) =>
        _types.SymbolOf(structure) is { } type && type.Locations.Any(location => location.IsInSource)
            ? [.. type.InstanceConstructors.Where(constructor => !constructor.IsImplicitlyDeclared).Select(constructor => Declare(constructor, []))]
            : [];

    public ImmutableArray<FunctionId> GenericMethods(InterfaceId contract) => DeclaredMethods(_types.SymbolOf(contract), true, false);

    private ImmutableArray<FunctionId> DeclaredMethods(INamedTypeSymbol? type, bool generic, bool explicitImplementations)
    {
        if (type is null || !type.Locations.Any(location => location.IsInSource))
        {
            return [];
        }

        return
        [
            .. type.GetMembers().OfType<IMethodSymbol>()
                .Where(method => method.IsGenericMethod == generic && !method.IsImplicitlyDeclared
                    && (method.MethodKind == MethodKind.Ordinary || explicitImplementations && method.MethodKind == MethodKind.ExplicitInterfaceImplementation))
                .Select(method => Declare(method, [])),
        ];
    }

    public Body? Lower(FunctionId function)
    {
        if (Primitives.Owns(function))
        {
            return Primitives.Lower(function);
        }

        if (Records.Owns(function))
        {
            return Records.LowerText(function);
        }

        if (Events.Owns(function))
        {
            return Events.Lower(function);
        }

        if (Closures.IsCFunction(function))
        {
            return Closures.CFunctionBody(function);
        }

        if (Closures.IsThunk(function))
        {
            return Closures.ThunkBody(function);
        }

        if (_regions.TryGetValue(function.Index, out ComptimeRegion? region))
        {
            return new BodyLowerer(this, region.Lambda, null, region).Lower();
        }

        if (HasErrors(function))
        {
            return null;
        }

        if (_symbols[function.Index] is { } member && BodyLowerer.IsEqualityComparer(member.ContainingType))
        {
            return ComparerBodies.Lower(Module, function, member);
        }

        if (_symbols[function.Index] is { Name: "Append" } append && CompilationFactory.IsRecordSupport(append))
        {
            return Records.LowerAppend(function, append);
        }

        if (_symbols[function.Index] is { } generated && RecordMembers.IsGenerated(generated))
        {
            Body? body = Records.Lower(function, generated);
            if (body is null)
            {
                ReportConstruct(_bodilessReferences.GetValueOrDefault(generated) ?? generated.Locations.FirstOrDefault() ?? Location.None, "the member " + generated.ToDisplayString());
            }

            return body;
        }

        if (_symbols[function.Index] is { MethodKind: MethodKind.EventAdd or MethodKind.EventRemove, AssociatedSymbol: IEventSymbol subscribed } accessor
            && Events.IsFieldLike(subscribed))
        {
            return Events.LowerAccessor(function, accessor);
        }

        _initializers.TryGetValue(function.Index, out IFieldSymbol? initialized);
        if ((initialized?.ContainingType.StaticConstructors.FirstOrDefault() ?? _symbols[function.Index]) is not { } method || method.IsExtern)
        {
            return null;
        }

        if (initialized is null && method.DeclaringSyntaxReferences.IsEmpty)
        {
            Location at = _bodilessReferences.GetValueOrDefault(method) ?? method.Locations.FirstOrDefault() ?? Location.None;
            ReportConstruct(at, "the member " + method.ToDisplayString());
            return null;
        }

        try
        {
            return new BodyLowerer(this, method.PartialImplementationPart ?? method, initialized).Lower();
        }
        catch (UnsupportedConstructException exception)
        {
            Report(DiagnosticCode.CD9001, exception.SourceLocation, exception.Message);
            return null;
        }
    }

    internal static bool IsDefaultBody(IMethodSymbol method) =>
        method.ContainingType.TypeKind == Microsoft.CodeAnalysis.TypeKind.Interface && TypeMapper.HasDefaultBody(method);

    internal bool IsReadOnlyMember(IMethodSymbol method) => method.MethodKind != MethodKind.Constructor && !method.IsInitOnly && (method.IsReadOnly || method.ContainingType.IsReadOnly);

    internal static EqualsValueClauseSyntax? InitializerOf(IFieldSymbol field) =>
        (field.AssociatedSymbol ?? field).DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax() switch
            {
                VariableDeclaratorSyntax declarator => declarator.Initializer,
                PropertyDeclarationSyntax property => property.Initializer,
                _ => null,
            })
            .FirstOrDefault(initializer => initializer is not null);

    internal GlobalId? ImportedArrayOf(IPropertySymbol property)
    {
        property = property.OriginalDefinition;
        if (_importedArrays.TryGetValue(property, out GlobalId existing))
        {
            return existing;
        }

        if (!property.IsStatic || property.GetMethod is null || ImportedOf(property) is not { } copier || !property.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "CDelta.CNameAttribute"))
        {
            return null;
        }

        GlobalId copied = copier.GlobalNamed(CNameOf(property))
            ?? throw new UnsupportedConstructException("the array " + CNameOf(property) + " is not in the declarations read from its headers", property.Locations.FirstOrDefault() ?? Location.None);
        Location location = property.Locations.FirstOrDefault() ?? Location.None;
        Module module = Module;
        int length = module.Types[module.Globals[copied.Index].Type.Index].B;
        TypeId element = _types.Map(((INamedTypeSymbol)property.Type).TypeArguments[0], location);
        GlobalId declared = Builder.DeclareGlobal(
            KeyFor(property),
            property.ContainingType.ToDisplayString(_typeFormat) + "." + property.Name,
            SpanOf(location),
            new Origin(OriginKind.CHeader, StringId.None, ImportIdOf(property.ContainingType), StringId.None, module.Intern(CNameOf(property))),
            Builder.ArrayOf(element, length),
            false,
            false,
            ConstId.None,
            LinkageKind.Extern,
            null);
        _importedArrays.Add(property, declared);
        return declared;
    }

    internal GlobalId DeclareEventGlobal(IEventSymbol declared)
    {
        declared = declared.OriginalDefinition;
        if (_eventGlobals.TryGetValue(declared, out GlobalId existing))
        {
            return existing;
        }

        Location location = declared.Locations.FirstOrDefault() ?? Location.None;
        if (declared.DeclaringSyntaxReferences is [{ } reference, ..] && reference.GetSyntax() is VariableDeclaratorSyntax { Initializer: not null })
        {
            throw new UnsupportedConstructException("an initializer of a static event is not supported yet", location);
        }

        Module module = Module;
        TypeId type = _types.Map(declared.Type, location);
        GlobalId id = Builder.DeclareGlobal(
            KeyFor(declared),
            declared.ContainingType.ToDisplayString(_typeFormat) + "." + declared.Name,
            SpanOf(location),
            Origin.FromSource(module.Intern(Language)),
            type,
            true,
            declared.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.ThreadStaticAttribute"),
            ZeroConstant(type),
            LinkageKind.Internal,
            null);
        Builder.SetTypeParams(id, [.. TypeMapper.AllTypeParameters(declared.ContainingType).Select(parameter => parameter.Name)]);
        _eventGlobals.Add(declared, id);
        return id;
    }

    private readonly Dictionary<IEventSymbol, GlobalId> _eventGlobals = new(SymbolEqualityComparer.Default);

    internal GlobalId DeclareGlobal(IFieldSymbol field)
    {
        field = field.OriginalDefinition;
        if (_globals.TryGetValue(field, out GlobalId existing))
        {
            return existing;
        }

        Location location = field.Locations.FirstOrDefault() ?? Location.None;
        Module module = Module;
        TypeId type;
        ConstId initializer;
        int importId = ImportIdOf(field.ContainingType);
        if (importId >= 0 && !field.IsConst && ImportedOf(field) is { } copier)
        {
            GlobalId copied = copier.GlobalNamed(CNameOf(field))
                ?? throw new UnsupportedConstructException("the variable " + CNameOf(field) + " is not in the declarations read from its headers", location);
            _globals.Add(field, copied);
            return copied;
        }

        if (importId >= 0 && !field.IsConst)
        {
            GlobalId imported = Builder.DeclareGlobal(
                KeyFor(field),
                field.ContainingType.ToDisplayString(_typeFormat) + "." + field.Name,
                SpanOf(location),
                new Origin(OriginKind.CHeader, StringId.None, importId, StringId.None, module.Intern(CNameOf(field))),
                _types.Map(field.Type, location),
                !field.IsReadOnly,
                false,
                ConstId.None,
                LinkageKind.Extern,
                null);
            _globals.Add(field, imported);
            return imported;
        }

        if (field.Type is IArrayTypeSymbol array)
        {
            (type, initializer) = ArrayGlobal(field, array, location);
        }
        else
        {
            type = _types.Map(field.Type, location);
            initializer = StaticInitializer(field, type, location);
        }

        GlobalId id = Builder.DeclareGlobal(
            KeyFor(field.AssociatedSymbol ?? field),
            field.ContainingType.ToDisplayString(_typeFormat) + "." + (field.AssociatedSymbol ?? field).Name,
            SpanOf(location),
            Origin.FromSource(module.Intern(Language)),
            type,
            !field.IsReadOnly,
            field.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "System.ThreadStaticAttribute"),
            initializer,
            LinkageKind.Internal,
            null);
        if (TypeMapper.ExportNameOf(field) is not null && TypeMapper.DocOf(field) is { } fieldDoc)
        {
            Builder.AddDoc(id, fieldDoc);
        }

        if (TypeMapper.ExportNameOf(field) is { } exportName)
        {
            module.Globals[id.Index] = module.Globals[id.Index] with { Linkage = LinkageKind.Export, ExportName = module.Intern(exportName), ExportWeak = IsWeak(field) };
        }

        if (initializer.IsNone)
        {
            module.Globals[id.Index] = module.Globals[id.Index] with { ComptimeInitializer = DeclareInitializer(field, type, location) };
        }

        if (SectionOf(field) is { } fieldSection)
        {
            module.Globals[id.Index] = module.Globals[id.Index] with { Section = module.Intern(fieldSection) };
        }

        IReadOnlyList<string> typeParameters = GlobalTypeParameters(field);
        if (typeParameters.Count > 0)
        {
            Builder.SetTypeParams(id, typeParameters);
            if (module.Globals[id.Index].ComptimeInitializer is { } generic)
            {
                Builder.SetTypeParams(generic, typeParameters);
            }
        }

        _globals.Add(field, id);
        module.Globals[id.Index] = module.Globals[id.Index] with { Attributes = Builder.ExtendAttributes(module.Globals[id.Index].Attributes, _types.AttributesOf(field)) };
        return id;
    }

    internal TypeId ReturnTypeOf(IMethodSymbol method, Location location)
    {
        if (method.ReturnType is not IArrayTypeSymbol { Rank: 1 } array)
        {
            return _types.Map(method.ReturnType, location);
        }

        int length = FixedArrays.LengthOf(method, ModelOf);
        if (length == FixedArrays.NotConstant)
        {
            if (_unsizedReturns.Add(method.OriginalDefinition))
            {
                Report(DiagnosticCode.CD4006, method.Locations.FirstOrDefault() ?? location, "the length of the returned array is not constant");
            }

            length = 0;
        }

        return Builder.ArrayOf(_types.Map(array.ElementType, location), length);
    }

    internal TypeId TypeOfGlobal(IFieldSymbol field, Location location) =>
        field.Type is IArrayTypeSymbol && _globals.TryGetValue(field, out GlobalId id)
            ? Module.Globals[id.Index].Type
            : _types.Map(field.Type, location);

    internal TypeId TypeOfLocal(ILocalSymbol local, Location location)
    {
        if (local.Type is not IArrayTypeSymbol { Rank: 1 } array)
        {
            return _types.Map(local.Type, location);
        }

        int length = FixedArrays.LengthOf(local, ModelOf);
        return length == FixedArrays.NotConstant
            ? throw new UnsupportedConstructException("an array local is initialized with a constant length", location)
            : Builder.ArrayOf(_types.Map(array.ElementType, location), length);
    }

    private static IReadOnlyList<string> GlobalTypeParameters(IFieldSymbol field) =>
        [.. TypeMapper.AllTypeParameters(field.ContainingType).Select(parameter => parameter.Name)];

    private (TypeId Type, ConstId Initializer) ArrayGlobal(IFieldSymbol field, IArrayTypeSymbol array, Location location)
    {
        TypeId element = _types.Map(array.ElementType, location);
        if (InitializerOf(field) is { } initializer)
        {
            SemanticModel model = ModelOf(initializer.SyntaxTree);
            IOperation? written = model.GetOperation(initializer.Value);
            if (written is IInvocationOperation { TargetMethod.ReturnType: IArrayTypeSymbol } computed)
            {
                return (ReturnTypeOf(computed.TargetMethod, location), ConstId.None);
            }

            if (written is IArrayCreationOperation { Initializer: null } zeroed && FixedArrays.LengthOf(zeroed) is var zeroedLength and not FixedArrays.NotConstant)
            {
                TypeId zeroedType = Builder.ArrayOf(element, zeroedLength);
                return (zeroedType, ZeroConstant(zeroedType));
            }

            IEnumerable<Microsoft.CodeAnalysis.CSharp.Syntax.ExpressionSyntax>? items = initializer.Value switch
            {
                Microsoft.CodeAnalysis.CSharp.Syntax.CollectionExpressionSyntax collection =>
                    collection.Elements.OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ExpressionElementSyntax>().Select(e => e.Expression),
                Microsoft.CodeAnalysis.CSharp.Syntax.ArrayCreationExpressionSyntax { Initializer: { } list } => list.Expressions,
                Microsoft.CodeAnalysis.CSharp.Syntax.ImplicitArrayCreationExpressionSyntax implicitArray => implicitArray.Initializer.Expressions,
                _ => null,
            };
            if (items is not null)
            {
                var constants = new List<ConstId>();
                foreach (Microsoft.CodeAnalysis.CSharp.Syntax.ExpressionSyntax item in items)
                {
                    Optional<object?> value = model.GetConstantValue(item);
                    if (!value.HasValue)
                    {
                        Report(DiagnosticCode.CD4006, item.GetLocation(), "this element is not a constant");
                        constants.Add(ZeroConstant(element));
                    }
                    else
                    {
                        constants.Add(ConstantOf(value.Value, element, array.ElementType));
                    }
                }

                TypeId listed = Builder.ArrayOf(element, constants.Count);
                return (listed, Builder.AggregateConstant(listed, constants));
            }

            Report(DiagnosticCode.CD4006, initializer.GetLocation(), "this initializer is not a list of constants");
        }

        TypeId empty = Builder.ArrayOf(element, 0);
        return (empty, Builder.AggregateConstant(empty, []));
    }

    private ConstId StaticInitializer(IFieldSymbol field, TypeId type, Location location)
    {
        if (InitializerOf(field) is not { } initializer)
        {
            return ZeroConstant(type);
        }

        Optional<object?> constant = ModelOf(initializer.SyntaxTree).GetConstantValue(initializer.Value);
        return constant.HasValue ? ConstantOf(constant.Value, type, field.Type) : ConstId.None;
    }

    internal void CopyCompilerAttributes(IMethodSymbol method, FunctionId function)
    {
        if (method.GetAttributes().Any(item => item.AttributeClass?.ToDisplayString() == "CDelta.AllocationPanicAttribute")
            || method is { MethodKind: MethodKind.EventAdd, AssociatedSymbol: IEventSymbol subscribed } && Events.IsFieldLike(subscribed))
        {
            Builder.AddMarkerAttribute(function, IrTypes.AllocationPanicAttribute);
        }

        if (method.GetAttributes().Any(item => item.AttributeClass?.ToDisplayString() == "CDelta.CompileErrorAtCallerAttribute"))
        {
            Builder.AddMarkerAttribute(function, IrTypes.CompileErrorAtCallerAttribute);
        }

        if (SafetyOf(method) is { } safety)
        {
            Module.Functions[function.Index] = Module.Functions[function.Index] with { Safety = safety };
        }

        if (IsStackTraceHidden(method) || IsStackTraceHidden(method.ContainingType))
        {
            Builder.AddMarkerAttribute(function, IrTypes.StackTraceHiddenAttribute);
        }

        if (method.GetAttributes().FirstOrDefault(item => item.AttributeClass?.ToDisplayString() == TestType) is { } test
            && test.NamedArguments.FirstOrDefault(pair => pair.Key == PanicsProperty).Value.Value is string panics)
        {
            Builder.AddTextAttribute(function, IrTypes.TestPanicsAttribute, IrTypes.TestPanicsArgument, panics);
        }

        AttributeData? quota = method.GetAttributes().FirstOrDefault(item => item.AttributeClass?.ToDisplayString() == "CDelta.ComptimeQuotaAttribute");
        if (quota is { ConstructorArguments: [{ Value: int branches }] })
        {
            Builder.AddIntegerAttribute(function, IrTypes.ComptimeQuotaAttribute, IrTypes.ComptimeQuotaArgument, branches);
        }
    }

    private static SafetyOverride? SafetyOf(IMethodSymbol method)
    {
        for (ISymbol? scope = method; scope is not null; scope = scope.ContainingSymbol)
        {
            if (scope.GetAttributes().FirstOrDefault(item => item.AttributeClass?.ToDisplayString() == "CDelta.SafetyAttribute") is { ConstructorArguments: [{ Value: bool enabled }] })
            {
                return enabled ? SafetyOverride.On : SafetyOverride.Off;
            }
        }

        return method.ContainingAssembly.GetAttributes().FirstOrDefault(item => item.AttributeClass?.ToDisplayString() == "CDelta.SafetyAttribute") is { ConstructorArguments: [{ Value: bool wanted }] }
            ? wanted ? SafetyOverride.On : SafetyOverride.Off
            : null;
    }

    private static bool IsStackTraceHidden(ISymbol symbol) =>
        symbol.GetAttributes().Any(item => item.AttributeClass?.ToDisplayString() == "System.Diagnostics.StackTraceHiddenAttribute");

    internal FunctionId DeclareRegion(ComptimeRegion region, string key, IReadOnlyList<string> typeParameters, Location location)
    {
        FunctionId id = Builder.DeclareFunction(
            key,
            key,
            SpanOf(location),
            Origin.FromSource(Module.Intern(Language)),
            [.. region.Captures.Select(captured => new ParamDecl(Module.Intern(captured.Name), _types.ParameterType(captured, location), ParamMode.Value, false, true))],
            false,
            _types.Map(region.Lambda.ReturnType, location),
            CallConv.Default,
            LinkageKind.Internal,
            null,
            [],
            ParamMode.Value);
        Builder.SetTypeParams(id, typeParameters);
        _regions.Add(id.Index, region);
        ReserveSymbol();
        return id;
    }

    internal static IReadOnlyList<string> EnclosingTypeParameterNames(IMethodSymbol function)
    {
        if (function.MethodKind is not (MethodKind.AnonymousFunction or MethodKind.LocalFunction))
        {
            return TypeParameterNames(function);
        }

        IReadOnlyList<string> enclosing = function.ContainingSymbol is IMethodSymbol method
            ? EnclosingTypeParameterNames(method)
            : [.. TypeMapper.AllTypeParameters(function.ContainingType).Select(parameter => parameter.Name)];
        return [.. enclosing, .. function.TypeParameters.Select(parameter => parameter.Name)];
    }

    internal static IReadOnlyList<string> TypeParameterNames(IMethodSymbol method)
    {
        var names = new List<string>();
        names.AddRange(TypeMapper.AllTypeParameters(method.ContainingType).Select(parameter => parameter.Name));
        names.AddRange(method.TypeParameters.Select(parameter => parameter.Name));
        if (IsDefaultBody(method))
        {
            names.Add(TypeMapper.SelfParameter);
        }

        return names;
    }

    private FunctionId DeclareInitializer(IFieldSymbol field, TypeId type, Location location)
    {
        string global = KeyFor(field.AssociatedSymbol ?? field);
        FunctionId id = Builder.DeclareFunction(
            global + InitializerKeySuffix,
            field.ContainingType.ToDisplayString(_typeFormat) + "." + (field.AssociatedSymbol ?? field).Name + InitializerKeySuffix,
            SpanOf(location),
            Origin.FromSource(Module.Intern(Language)),
            [],
            false,
            type,
            CallConv.Default,
            LinkageKind.Internal,
            null,
            [],
            ParamMode.Value);
        _initializers.Add(id.Index, field);
        ReserveSymbol();
        return id;
    }

    private ConstId ConstantOf(object? value, TypeId type, ITypeSymbol symbol)
    {
        if (value is null)
        {
            return Builder.NullConstant(type);
        }

        if (value is bool flag)
        {
            return Builder.BoolConstant(type, flag);
        }

        Int128 number = value switch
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
            _ => throw new UnsupportedConstructException("the constant of type " + symbol.ToDisplayString() + " is not supported yet", Location.None),
        };
        return Builder.IntConstant(type, number);
    }

    internal ConstId ZeroConstant(TypeId type)
    {
        TypeNode node = Module.Types[type.Index];
        switch (node.Kind)
        {
            case TypeKind.Bool:
                return Builder.BoolConstant(type, false);
            case TypeKind.Ptr:
                return Builder.NullConstant(type);
            case TypeKind.F32 or TypeKind.F64 or TypeKind.F16:
                return Builder.FloatConstant(type, 0);
            case TypeKind.Slice:
                TypeId elementPointer = Builder.Pointer(new TypeId(node.A), TypeFlags.Nullable | TypeFlags.Many | (node.Flags & TypeFlags.Const));
                return Builder.AggregateConstant(type, [Builder.NullConstant(elementPointer), Builder.IntConstant(Builder.Primitive(TypeKind.I32), 0)]);
            case TypeKind.Optional:
                return Builder.AggregateConstant(type, [ZeroConstant(new TypeId(node.A)), Builder.BoolConstant(Builder.Primitive(TypeKind.Bool), false)]);
            case TypeKind.Result:
                var parts = new List<ConstId>();
                if (Module.Types[node.A].Kind != TypeKind.Void)
                {
                    parts.Add(ZeroConstant(new TypeId(node.A)));
                }

                parts.Add(Builder.IntConstant(Builder.Primitive(TypeKind.U16), 0));
                return Builder.AggregateConstant(type, parts);
            case TypeKind.Closure:
                TypeId contextPointer = Closures.ContextType();
                return Builder.AggregateConstant(type, [Builder.NullConstant(contextPointer), Builder.NullConstant(contextPointer)]);
            case TypeKind.Dyn:
                TypeId voidPointer = Builder.Pointer(Builder.Primitive(TypeKind.Void), TypeFlags.Nullable | TypeFlags.Many);
                return Builder.AggregateConstant(type, [Builder.NullConstant(voidPointer), Builder.NullConstant(voidPointer)]);
            case TypeKind.Union:
                return Builder.AggregateConstant(type, []);
            case TypeKind.Array:
                var elements = new List<ConstId>();
                for (int i = 0; i < node.B; i++)
                {
                    elements.Add(ZeroConstant(new TypeId(node.A)));
                }

                return Builder.AggregateConstant(type, elements);
            case TypeKind.Struct:
                StructDecl declaration = Module.Structs[node.A];
                var fields = new List<ConstId>();
                for (int i = 0; i < declaration.Fields.Count; i++)
                {
                    fields.Add(ZeroConstant(IrSubstitution.FieldType(Module, node, i)));
                }

                return Builder.AggregateConstant(type, fields);
            default:
                return Builder.IntConstant(type, 0);
        }
    }

    internal TypeMapper Types => _types;

    internal SourceSpan SpanOf(Location location)
    {
        if (location.SourceTree is null || !_sourceIds.TryGetValue(location.SourceTree.FilePath, out SourceId file))
        {
            return SourceSpan.None;
        }

        LinePosition start = location.GetLineSpan().StartLinePosition;
        return new SourceSpan(file, start.Line + 1, start.Character + 1);
    }

    internal void Report(DiagnosticCode code, Location location, string note) =>
        _diagnostics.Add(code, Position(location), new Note(null, note));

    private void ReportConstruct(Location location, string construct) =>
        _diagnostics.Add(new CDelta.Diagnostics.Diagnostic(DiagnosticCode.CD1000, Position(location), [], construct));

    private static CDelta.Diagnostics.Location Position(Location location)
    {
        FileLinePositionSpan span = location.GetLineSpan();
        return new CDelta.Diagnostics.Location(span.Path, span.StartLinePosition.Line + 1, span.StartLinePosition.Character + 1);
    }

    private static bool IsMainReturn(ITypeSymbol type) =>
        type.SpecialType is SpecialType.System_Void or SpecialType.System_Int32
        || type is INamedTypeSymbol { Name: "Result", ContainingNamespace: { Name: "CDelta", ContainingNamespace.IsGlobalNamespace: true } } result
            && (result.TypeArguments.Length == 0 || result.TypeArguments.Length == 1 && result.TypeArguments[0].SpecialType == SpecialType.System_Int32);

    private IEnumerable<IMethodSymbol> PanicHandlerCandidates() =>
        MethodsOfAssembly()
            .Where(m => m.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == PanicHandlerType))
            .OrderBy(m => m.GetDocumentationCommentId(), StringComparer.Ordinal)
            .Take(1);

    private IEnumerable<IMethodSymbol> TestCandidates() =>
        MethodsOfAssembly()
            .Where(method => method.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == TestType)
                && SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, _compilation.Assembly))
            .OrderBy(m => m.GetDocumentationCommentId(), StringComparer.Ordinal);

    private IEnumerable<(IMethodSymbol Method, string Role)> TestScopeMethods()
    {
        INamedTypeSymbol? scope = _compilations.Select(compilation => compilation.Assembly.GetTypeByMetadataName(TestScopeType)).FirstOrDefault(type => type is not null);
        if (scope is null)
        {
            yield break;
        }

        foreach ((string name, string role) in _testScopeRoles)
        {
            yield return (scope.GetMembers(name).OfType<IMethodSymbol>().Single(), role);
        }
    }

    private IEnumerable<IMethodSymbol> ExportCandidates() =>
        MethodsOfAssembly()
            .Where(m => ExportAttributeOf(m) is not null && !IsBridged(m))
            .OrderBy(m => m.GetDocumentationCommentId(), StringComparer.Ordinal);

    private HashSet<(IAssemblySymbol, string)>? _bridged;

    /// <summary>Whether a generated function takes the C name of an export, which then keeps no symbol of its own.</summary>
    private bool IsBridged(IMethodSymbol method) =>
        !InBridge(method) && (_bridged ??= BridgedNames()).Contains((method.ContainingAssembly, ExportNameOf(method)));

    private static bool InBridge(ISymbol symbol) =>
        symbol.Locations.FirstOrDefault()?.SourceTree?.FilePath.EndsWith(GeneratedFiles.ExportsSuffix, StringComparison.Ordinal) ?? false;

    private HashSet<(IAssemblySymbol, string)> BridgedNames()
    {
        var names = new HashSet<(IAssemblySymbol, string)>();
        foreach (CSharpCompilation compilation in _compilations)
        {
            foreach (SyntaxTree tree in compilation.SyntaxTrees.Where(tree => tree.FilePath.EndsWith(GeneratedFiles.ExportsSuffix, StringComparison.Ordinal)))
            {
                SemanticModel model = compilation.GetSemanticModel(tree);
                foreach (MethodDeclarationSyntax declaration in tree.GetRoot().DescendantNodes().OfType<MethodDeclarationSyntax>())
                {
                    if (model.GetDeclaredSymbol(declaration) is IMethodSymbol method && ExportAttributeOf(method) is not null)
                    {
                        names.Add((compilation.Assembly, ExportNameOf(method)));
                    }
                }
            }
        }

        return names;
    }

    private static AttributeData? ExportAttributeOf(ISymbol symbol) =>
        symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == ExportType);

    internal static string ExportNameOf(IMethodSymbol method) =>
        ExportAttributeOf(method) is { ConstructorArguments: [{ Value: string name }] } ? name : method.Name;

    internal const string CMacroType = "CDelta.CMacroAttribute";

    internal static AttributeData? CMacroOf(ISymbol symbol) =>
        symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == CMacroType);

    internal static bool IsCMacroMethod(IMethodSymbol method) => method is { IsStatic: true, IsExtern: true } && CMacroOf(method) is not null;

    internal static bool IsCMacroField(IFieldSymbol field) => field is { IsStatic: true, IsReadOnly: true } && CMacroOf(field) is not null;

    internal static (string Text, bool Template) MacroTextOf(ISymbol symbol) =>
        CMacroOf(symbol) is { ConstructorArguments: { Length: 1 } arguments } && arguments[0].Value is string template
            ? (template, true)
            : (CNameOf(symbol), false);

    private readonly Dictionary<IFieldSymbol, FunctionId> _macroFields = new(SymbolEqualityComparer.Default);

    internal FunctionId DeclareMacroField(IFieldSymbol field)
    {
        field = field.OriginalDefinition;
        if (_macroFields.TryGetValue(field, out FunctionId existing))
        {
            return existing;
        }

        Location location = field.Locations.FirstOrDefault() ?? Location.None;
        string text = MacroTextOf(field).Text;
        FunctionId id = Builder.DeclareFunction(
            "macro-field:" + KeyFor(field),
            field.ContainingType.ToDisplayString(_typeFormat) + "." + field.Name,
            SpanOf(location),
            new Origin(OriginKind.CHeader, StringId.None, ImportIdOf(field.ContainingType), StringId.None, Module.Intern(text)),
            [],
            false,
            _types.Map(field.Type, location),
            CallConv.Default,
            LinkageKind.CMacro,
            text,
            []);
        Module.Functions[id.Index] = Module.Functions[id.Index] with { MacroTemplate = true };
        _macroFields.Add(field, id);
        ReserveSymbol();
        return id;
    }

    private static bool IsWeak(ISymbol symbol) =>
        symbol.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == WeakType);

    private static string? SectionOf(ISymbol symbol) =>
        symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == SectionType) is { ConstructorArguments: [{ Value: string name }] } ? name : null;

    private IEnumerable<INamedTypeSymbol> TypesOfAssembly()
    {
        var pending = new Stack<INamespaceOrTypeSymbol>();
        foreach (CSharpCompilation compilation in _compilations)
        {
            pending.Push(compilation.Assembly.GlobalNamespace);
        }

        var found = new List<INamedTypeSymbol>();
        while (pending.Count > 0)
        {
            foreach (ISymbol member in pending.Pop().GetMembers())
            {
                switch (member)
                {
                    case INamedTypeSymbol type:
                        found.Add(type);
                        pending.Push(type);
                        break;
                    case INamespaceSymbol space:
                        pending.Push(space);
                        break;
                }
            }
        }

        return found.OrderBy(t => t.GetDocumentationCommentId(), StringComparer.Ordinal);
    }

    private IEnumerable<IFieldSymbol> FieldsOfAssembly() =>
        TypesOfAssembly().SelectMany(t => t.GetMembers().OfType<IFieldSymbol>());

    private IEnumerable<IMethodSymbol> MethodsOfAssembly()
    {
        var pending = new Stack<INamespaceOrTypeSymbol>();
        foreach (CSharpCompilation compilation in _compilations)
        {
            pending.Push(compilation.Assembly.GlobalNamespace);
        }

        var found = new List<IMethodSymbol>();
        while (pending.Count > 0)
        {
            foreach (ISymbol member in pending.Pop().GetMembers())
            {
                switch (member)
                {
                    case INamespaceOrTypeSymbol container:
                        pending.Push(container);
                        break;
                    case IMethodSymbol method:
                        found.Add(method);
                        break;
                }
            }
        }

        return found;
    }

    private const string TopLevelEntryName = "Program.Main";

    internal static bool IsTopLevelEntry(IMethodSymbol method) =>
        method.Name == "<Main>$";

    private IEnumerable<IMethodSymbol> EntryPointCandidates()
    {
        if (_compilation.GetEntryPoint(default) is { } entry && IsTopLevelEntry(entry))
        {
            return [entry];
        }

        var pending = new Stack<INamespaceOrTypeSymbol>();
        pending.Push(_compilation.Assembly.GlobalNamespace);
        var found = new List<IMethodSymbol>();
        while (pending.Count > 0)
        {
            foreach (ISymbol member in pending.Pop().GetMembers())
            {
                switch (member)
                {
                    case INamespaceOrTypeSymbol container:
                        pending.Push(container);
                        break;
                    case IMethodSymbol { Name: MainName, IsStatic: true, Parameters.Length: 0 } method
                        when IsMainReturn(method.ReturnType) && method.TypeParameters.Length == 0:
                        found.Add(method);
                        break;
                }
            }
        }

        return found.OrderBy(m => m.GetDocumentationCommentId(), StringComparer.Ordinal);
    }

    private IReadOnlyList<INamedTypeSymbol> ImplementersOf(INamedTypeSymbol contract)
    {
        var found = new List<INamedTypeSymbol>();
        void Visit(INamespaceOrTypeSymbol container)
        {
            foreach (INamedTypeSymbol type in container.GetTypeMembers())
            {
                if (type.TypeKind == Microsoft.CodeAnalysis.TypeKind.Struct && type.AllInterfaces.Any(candidate => SymbolEqualityComparer.Default.Equals(candidate.OriginalDefinition, contract)))
                {
                    found.Add(type);
                }

                Visit(type);
            }

            if (container is INamespaceSymbol space)
            {
                foreach (INamespaceSymbol nested in space.GetNamespaceMembers())
                {
                    Visit(nested);
                }
            }
        }

        foreach (CSharpCompilation compilation in _compilations)
        {
            Visit(compilation.Assembly.GlobalNamespace);
        }

        return found
            .OrderBy(type => type.Locations[0].SourceTree?.FilePath, StringComparer.Ordinal)
            .ThenBy(type => type.Locations[0].SourceSpan.Start)
            .ToList();
    }

    private readonly Queue<(INamedTypeSymbol Type, StructId Id)> _pendingImpls = new();
    private int _declaring;

    private void QueueImpls(INamedTypeSymbol type, StructId id)
    {
        _pendingImpls.Enqueue((type, id));
        if (_declaring == 0)
        {
            DrainImpls();
        }
    }

    private void DrainImpls()
    {
        while (_pendingImpls.Count > 0)
        {
            (INamedTypeSymbol type, StructId id) = _pendingImpls.Dequeue();
            DeclareImpls(type, id);
        }
    }

    private void DeclareParameterlessConstructor(INamedTypeSymbol type)
    {
        if (type.TypeKind == Microsoft.CodeAnalysis.TypeKind.Struct
            && type.OriginalDefinition.InstanceConstructors.FirstOrDefault(
                constructor => constructor.Parameters.IsEmpty && !constructor.IsImplicitlyDeclared && !constructor.DeclaringSyntaxReferences.IsEmpty) is { } declared)
        {
            Declare(declared);
        }
    }

    private readonly HashSet<INamedTypeSymbol> _closedImpls = new(SymbolEqualityComparer.Default);

    public void EnsureClosedImpls(ITypeSymbol concrete)
    {
        if (concrete is INamedTypeSymbol { IsGenericType: true, TypeKind: Microsoft.CodeAnalysis.TypeKind.Struct } named
            && !named.IsUnboundGenericType
            && !MentionsTypeParameter(named)
            && _closedImpls.Add(named))
        {
            DeclareImpls(named, default);
        }
    }

    private static bool MentionsTypeParameter(ITypeSymbol type) => type switch
    {
        ITypeParameterSymbol => true,
        INamedTypeSymbol named => named.TypeArguments.Any(MentionsTypeParameter),
        IArrayTypeSymbol array => MentionsTypeParameter(array.ElementType),
        IPointerTypeSymbol pointer => MentionsTypeParameter(pointer.PointedAtType),
        _ => false,
    };

    private void DeclareImpls(INamedTypeSymbol type, StructId id)
    {
        Location location = type.Locations.FirstOrDefault() ?? Location.None;
        TypeId concrete = _types.Map(type, location);
        TypeListId typeArgs = type.IsGenericType
            ? Module.TypeList([.. TypeMapper.AllTypeArguments(type).Select(argument => _types.Map(argument, location).Index)])
            : TypeListId.None;
        DeclareParameterlessConstructor(type);
        if (type.Locations.Any(found => found.IsInSource)
            && (RecordMembers.IsRecordStruct(type) || RecordMembers.DeclaredOverride(type, WellKnownMemberNames.ObjectToString) is not null))
        {
            Records.DeclareText(type, concrete, typeArgs);
        }

        if (RecordMembers.DeclaredOverride(type, WellKnownMemberNames.ObjectGetHashCode) is { } hashCode)
        {
            DeclareHashOverride(concrete, KeyFor(type), hashCode, typeArgs);
        }

        foreach (INamedTypeSymbol contract in type.AllInterfaces)
        {
            var methods = new List<ImplMethod>();
            foreach (IMethodSymbol member in contract.AllInterfaces.Prepend(contract).SelectMany(candidate => candidate.GetMembers().OfType<IMethodSymbol>()))
            {
                if (!TypeMapper.IsContractMember(member)
                    || ImplementationOf(type, member) is not IMethodSymbol implementation)
                {
                    continue;
                }

                TypeListId arguments = typeArgs;
                if (IsDefaultBody(implementation))
                {
                    arguments = Module.TypeList([
                        .. TypeMapper.AllTypeArguments(implementation.ContainingType).Select(argument => _types.Map(argument, location).Index),
                        concrete.Index,
                    ]);
                }

                methods.Add(new ImplMethod(Module.Intern(member.Name), Declare(implementation), arguments));
            }

            TypeId interfaceType = _types.InterfaceType(contract, location);
            string key = KeyFor(type) + ":" + IrPrinter.TypeText(Module, interfaceType);
            Builder.DeclareImpl(key, concrete, interfaceType, methods);
        }
    }

    private void DeclareHashOverride(TypeId concrete, string typeKey, IMethodSymbol hashCode, TypeListId typeArgs)
    {
        if (!Module.InterfacesByKey.TryGetValue(IrTypes.HashOverrideKey, out InterfaceId contract))
        {
            contract = Builder.DeclareInterface(IrTypes.HashOverrideKey, IrTypes.HashOverrideKey, SourceSpan.None, ["T"]);
        }

        TypeId interfaceType = Builder.InterfaceType(contract, [concrete]);
        Builder.DeclareImpl(
            typeKey + ":" + IrPrinter.TypeText(Module, interfaceType),
            concrete,
            interfaceType,
            [new ImplMethod(Module.Intern(hashCode.Name), Declare(hashCode), typeArgs)]);
    }

    private static ISymbol? ImplementationOf(INamedTypeSymbol type, IMethodSymbol member)
    {
        ISymbol? implementation = type.FindImplementationForInterfaceMember(member);
        return SymbolEqualityComparer.Default.Equals(implementation, member) && UncheckedFormOf(member) is { } plain
            ? type.FindImplementationForInterfaceMember(plain)
            : implementation;
    }

    private static IMethodSymbol? UncheckedFormOf(IMethodSymbol member) =>
        member.MethodKind == MethodKind.UserDefinedOperator && member.Name.StartsWith(CheckedOperatorPrefix, StringComparison.Ordinal) && !member.Locations.Any(location => location.IsInSource)
            ? member.ContainingType.GetMembers(OperatorPrefix + member.Name[CheckedOperatorPrefix.Length..]).OfType<IMethodSymbol>().FirstOrDefault()
            : null;

    private FunctionId Declare(IMethodSymbol method, IReadOnlyList<string> attributes)
    {
        _declaring++;
        try
        {
            return DeclareFunction(method, attributes);
        }
        finally
        {
            _declaring--;
            if (_declaring == 0)
            {
                DrainImpls();
            }
        }
    }

    internal static bool HasThis(IMethodSymbol method) => !method.IsStatic && !method.ContainingType.IsExtension;

    internal static IReadOnlyList<IParameterSymbol> ParametersOf(IMethodSymbol method) =>
        !method.IsStatic && method.ContainingType is { IsExtension: true, ExtensionParameter: { } receiver }
            ? [receiver, .. method.Parameters]
            : method.Parameters;

    private static IMethodSymbol BlockMemberOf(IMethodSymbol method) =>
        !method.IsImplicitlyDeclared || !method.IsStatic
            ? method
            : method.ContainingType.GetTypeMembers()
                .Where(block => block.IsExtension)
                .SelectMany(block => block.GetMembers().OfType<IMethodSymbol>())
                .FirstOrDefault(member => SymbolEqualityComparer.Default.Equals(member.AssociatedExtensionImplementation, method)) ?? method;

    private static INamedTypeSymbol DeclaringClass(IMethodSymbol method) =>
        method.ContainingType.IsExtension ? method.ContainingType.ContainingType : method.ContainingType;

    private static bool IsComptime(IMethodSymbol method, IParameterSymbol parameter) =>
        (CMacroOf(method) is null || parameter.Type.SpecialType == SpecialType.System_String)
        && parameter.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "CDelta.ComptimeAttribute");

    private FunctionId DeclareFunction(IMethodSymbol method, IReadOnlyList<string> attributes)
    {
        method = BlockMemberOf(method.OriginalDefinition);
        if (_functions.TryGetValue(method, out FunctionId existing))
        {
            return existing;
        }

        if (method.IsExtern && !IsCMacroMethod(method) && method.GetDllImportData() is null && ImportedOf(method) is { } copier)
        {
            FunctionId imported = copier.FunctionNamed(CNameOf(method))
                ?? throw new UnsupportedConstructException("the function " + CNameOf(method) + " is not in the declarations read from its headers", method.Locations.FirstOrDefault() ?? Location.None);
            _functions.Add(method, imported);
            _symbols[imported.Index] = method;
            return imported;
        }

        Location location = method.Locations.FirstOrDefault() ?? Location.None;
        bool topLevel = IsTopLevelEntry(method);
        string key = topLevel ? TopLevelEntryName : KeyFor(method.AssociatedExtensionImplementation ?? method);
        string name = topLevel ? TopLevelEntryName : DeclaringClass(method).ToDisplayString(_typeFormat) + "." + method.Name;
        Module module = Module;

        var parameters = new List<ParamDecl>();
        if (HasThis(method))
        {
            bool readOnly = IsReadOnlyMember(method);
            TypeId self = IsDefaultBody(method) ? Builder.ParamType(TypeMapper.SelfParameter) : _types.Map(method.ContainingType, location);
            parameters.Add(new ParamDecl(
                module.Intern("this"),
                Builder.Pointer(self, readOnly ? TypeFlags.Const : TypeFlags.None),
                readOnly ? ParamMode.RefReadonly : ParamMode.Ref));
        }

        foreach (IParameterSymbol parameter in topLevel ? [] : ParametersOf(method))
        {
            parameters.Add(new ParamDecl(
                module.Intern(parameter.Name),
                _types.ParameterType(parameter, location),
                TypeMapper.ModeOf(parameter.RefKind),
                parameter.GetAttributes().Any(a => a.AttributeClass?.ToDisplayString() == "CDelta.NoAliasAttribute"),
                IsComptime(method, parameter),
                Builder.ExtendAttributes(IdRange.Empty, _types.AttributesOf(parameter))));
        }

        Origin origin = CompilationFactory.IsRecordSupport(method) ? Origin.Synthetic : Origin.FromSource(module.Intern(Language));
        LinkageKind linkage = LinkageKind.Internal;
        string? exportName = null;
        if (ExportAttributeOf(method) is not null && !IsBridged(method))
        {
            linkage = LinkageKind.Export;
            exportName = ExportNameOf(method);
        }

        CallConv conv = CallConv.Default;
        bool macro = IsCMacroMethod(method);
        string? macroText = null;
        bool macroTemplate = false;
        if (macro)
        {
            (macroText, macroTemplate) = MacroTextOf(method);
            linkage = LinkageKind.CMacro;
            exportName = macroText;
            origin = new Origin(OriginKind.CHeader, StringId.None, ImportIdOf(method.ContainingType), StringId.None, module.Intern(macroText));
        }
        else if (method.IsExtern)
        {
            DllImportData? import = method.GetDllImportData();
            int importId = ImportIdOf(method.ContainingType);
            if (import is null && importId < 0)
            {
                throw new UnsupportedConstructException("an extern method needs [DllImport] at this stage", location);
            }

            linkage = LinkageKind.Extern;
            if (import is null)
            {
                origin = new Origin(OriginKind.CHeader, StringId.None, importId, StringId.None, module.Intern(CNameOf(method)));
            }
            else
            {
                origin = Origin.FromLibrary(
                    module.Intern(import.ModuleName ?? string.Empty),
                    module.Intern(import.EntryPointName ?? method.Name));
                conv = import.CallingConvention switch
                {
                    System.Runtime.InteropServices.CallingConvention.Cdecl => CallConv.Cdecl,
                    System.Runtime.InteropServices.CallingConvention.StdCall => CallConv.Stdcall,
                    System.Runtime.InteropServices.CallingConvention.FastCall => CallConv.Fastcall,
                    System.Runtime.InteropServices.CallingConvention.ThisCall => CallConv.Thiscall,
                    _ => CallConv.Default,
                };
            }
        }

        AttributeData? interrupt = method.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == InterruptType);
        if (interrupt is not null)
        {
            attributes = [.. attributes, IrTypes.InterruptAttribute];
        }

        if (BodyLowerer.IsEqualityComparer(method.ContainingType) || RecordMembers.IsGenerated(method) && method.Name == WellKnownMemberNames.ObjectEquals)
        {
            origin = Origin.Synthetic;
        }

        FunctionId id = Builder.DeclareFunction(
            key,
            name,
            SpanOf(location),
            origin,
            parameters,
            method.IsVararg,
            _types.ReferenceType(ReturnTypeOf(method, location), method.RefKind),
            conv,
            linkage,
            exportName,
            attributes,
            TypeMapper.ModeOf(method.RefKind));
        if (macro)
        {
            module.Functions[id.Index] = module.Functions[id.Index] with { MacroTemplate = macroTemplate };
        }

        CopyCompilerAttributes(method, id);
        if (interrupt is { ConstructorArguments: [{ Value: int kind }] })
        {
            Builder.SetAttributeArguments(
                module.Functions[id.Index].Attributes,
                attributes.Count - 1,
                [("kind", Builder.IntConstant(Builder.Primitive(TypeKind.I32), kind))]);
        }

        if (linkage == LinkageKind.Export && TypeMapper.DocOf(method) is { } methodDoc)
        {
            Builder.AddDoc(id, methodDoc);
        }

        if (linkage == LinkageKind.Export && IsWeak(method))
        {
            module.Functions[id.Index] = module.Functions[id.Index] with { ExportWeak = true };
        }

        if (!(ExportAttributeOf(method) is not null && IsBridged(method)) && SectionOf(method) is { } methodSection)
        {
            module.Functions[id.Index] = module.Functions[id.Index] with { Section = module.Intern(methodSection) };
        }

        Builder.SetTypeParams(id, TypeParameterNames(method));
        _functions.Add(method, id);
        _symbols.Add(method);
        module.Functions[id.Index] = module.Functions[id.Index] with { Attributes = Builder.ExtendAttributes(module.Functions[id.Index].Attributes, _types.AttributesOf(method)) };
        return id;
    }

    private readonly Dictionary<INamedTypeSymbol, int> _imports = new(SymbolEqualityComparer.Default);

    internal int ImportIdOf(INamedTypeSymbol? type)
    {
        for (INamedTypeSymbol? current = type; current is not null; current = current.ContainingType)
        {
            AttributeData? attribute = current.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "CDelta.ImportAttribute");
            if (attribute is null)
            {
                continue;
            }

            if (_imports.TryGetValue(current, out int existing))
            {
                return existing;
            }

            var headers = new List<string>();
            if (attribute.ConstructorArguments.Length > 0)
            {
                headers.AddRange(attribute.ConstructorArguments[0].Values.Select(v => (string)v.Value!));
            }

            List<string> Named(string name) =>
                [.. attribute.NamedArguments.Where(a => a.Key == name).SelectMany(a => a.Value.Values).Select(v => (string)v.Value!)];
            int id = Builder.AddCImport(new CImportDecl(headers, Named("Defines"), Named("IncludeDirs")));
            _imports[current] = id;
            return id;
        }

        return -1;
    }

    internal static string CNameOf(ISymbol symbol)
    {
        AttributeData? attribute = symbol.GetAttributes().FirstOrDefault(a => a.AttributeClass?.ToDisplayString() == "CDelta.CNameAttribute");
        return attribute is { ConstructorArguments.Length: > 0 } ? (string)attribute.ConstructorArguments[0].Value! : symbol.Name;
    }
}
