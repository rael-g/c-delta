using System.Globalization;
using System.Text;
using ClangSharp.Interop;
using CDelta.Diagnostics;
using CDelta.Ir;
using IrTypeKind = CDelta.Ir.TypeKind;

namespace CDelta.Frontend.C;

public static unsafe class CHeaderReader
{
    private const string SyntheticName = "cdelta_imports.h";
    private const string NoBuiltinSearch = "-nobuiltininc";
    private const string AfterEveryDirectory = "-idirafter";
    private const string MacroPrefix = "__cdelta_macro_";
    private const string AddressPrefix = "__cdelta_address_";
    private const string MicrosoftBitFields = "-mms-bitfields";
    private static readonly HashSet<string> _microsoftBitFieldTargets = ["x86_64-windows-gnu", "x86_64-windows-msvc"];
    private const string UnsupportedAttribute = "cdelta.Unsupported";

    public static string BuiltinHeaders { get; } = Path.Combine(AppContext.BaseDirectory, "lib", "clang", "include");

    public static CImportResult Read(string moduleName, IReadOnlyList<ImportRequest> imports, ReadOptions options, DiagnosticBag diagnostics)
    {
        var module = new Module(moduleName) { Stage = ModuleStage.Lowered };
        var builder = new ModuleBuilder(module);
        var unsupported = new Dictionary<string, string>();
        if (!CheckDefines(imports, diagnostics))
        {
            return new CImportResult(module, [], unsupported);
        }

        string directory = Path.Combine(Path.GetTempPath(), "cdelta-c-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string source = Path.Combine(directory, SyntheticName);
            File.WriteAllText(source, SyntheticSource(imports, options));
            string[] arguments = Arguments(imports, options);
            using var index = CXIndex.Create();
            using CXTranslationUnit unit = Parse(index, source, arguments, diagnostics);
            if (unit.Handle == IntPtr.Zero || diagnostics.HasError)
            {
                return new CImportResult(module, [], unsupported);
            }

            List<CXCursor> cursors = TopLevel(unit);
            IReadOnlyDictionary<string, string> typedefs = TypedefNames(cursors);
            var pending = new PendingAnnotations();
            var translator = new CTypeTranslator(builder, 0, typedefs, pending, diagnostics);
            for (int i = 0; i < imports.Count; i++)
            {
                builder.AddCImport(new CImportDecl(imports[i].Headers, imports[i].Defines, imports[i].IncludeDirs));
            }

            foreach (CXCursor cursor in cursors)
            {
                ReadDeclaration(cursor, builder, translator, unsupported, pending, diagnostics);
            }

            while (translator.PendingRecords.Count > 0)
            {
                CXCursor[] records = [.. translator.PendingRecords];
                translator.ClearPending();
                foreach (CXCursor record in records)
                {
                    translator.DefineRecord(record);
                }
            }

            IReadOnlyList<ImportedMacro> macros = ReadMacros(index, source, arguments, cursors, translator);
            foreach (AnnotationManifest manifest in options.Manifests ?? [])
            {
                AnnotationManifestReader.Read(manifest, pending, diagnostics);
            }

            var annotator = new Annotator(builder, diagnostics, macros);
            annotator.Apply(pending);
            foreach ((string key, string reason) in translator.UnsupportedRecords)
            {
                unsupported["struct:" + key] = reason;
            }

            return new CImportResult(module, macros, unsupported, OpenedFiles(unit, source), annotator.Sites, Inclusions(unit));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static bool CheckDefines(IReadOnlyList<ImportRequest> imports, DiagnosticBag diagnostics)
    {
        var seen = new Dictionary<string, string>();
        foreach (ImportRequest import in imports)
        {
            foreach (string define in import.Defines)
            {
                int equals = define.IndexOf('=');
                string name = equals < 0 ? define : define[..equals];
                string value = equals < 0 ? "1" : define[(equals + 1)..];
                if (seen.TryGetValue(name, out string? previous) && previous != value)
                {
                    diagnostics.Add(DiagnosticCode.CD6009, new Location(SyntheticName, 1, 1), new Note(null, "the macro " + name + " is defined as " + previous + " and as " + value));
                    return false;
                }

                seen[name] = value;
            }
        }

        return true;
    }

    private static string SyntheticSource(IReadOnlyList<ImportRequest> imports, ReadOptions options)
    {
        var text = new StringBuilder();
        foreach (string define in options.Defines.Concat(imports.SelectMany(i => i.Defines)).Distinct())
        {
            int equals = define.IndexOf('=');
            text.Append("#define ").Append(equals < 0 ? define + " 1" : define[..equals] + " " + define[(equals + 1)..]).Append('\n');
        }

        foreach (string header in imports.SelectMany(i => i.Headers).Distinct())
        {
            text.Append("#include \"").Append(header).Append("\"\n");
        }

        return text.ToString();
    }

    private static string[] Arguments(IReadOnlyList<ImportRequest> imports, ReadOptions options)
    {
        var arguments = new List<string> { "-target", options.Target, "-std=c11", "-fparse-all-comments" };
        if (_microsoftBitFieldTargets.Contains(options.Target))
        {
            arguments.Add(MicrosoftBitFields);
        }

        arguments.Add(NoBuiltinSearch);
        foreach (string directory in options.SystemIncludeDirs.Prepend(BuiltinHeaders))
        {
            arguments.Add("-isystem");
            arguments.Add(directory);
        }

        foreach (string directory in options.IncludeDirs.Concat(imports.SelectMany(i => i.IncludeDirs)).Distinct())
        {
            arguments.Add("-I");
            arguments.Add(directory);
        }

        foreach (string directory in options.BuiltinIncludeDirs ?? [])
        {
            arguments.Add(AfterEveryDirectory);
            arguments.Add(directory);
        }

        return [.. arguments];
    }

    private static CXTranslationUnit Parse(CXIndex index, string source, string[] arguments, DiagnosticBag diagnostics)
    {
        CXTranslationUnit_Flags flags = CXTranslationUnit_Flags.CXTranslationUnit_DetailedPreprocessingRecord;
        CXErrorCode code = CXTranslationUnit.TryParse(index, source, arguments, [], flags, out CXTranslationUnit unit);
        if (code != CXErrorCode.CXError_Success)
        {
            diagnostics.Add(DiagnosticCode.CD6001, new Location(source, 1, 1), new Note(null, "libclang could not parse the headers: " + code));
            return default;
        }

        for (uint i = 0; i < unit.NumDiagnostics; i++)
        {
            using CXDiagnostic diagnostic = unit.GetDiagnostic(i);
            if (diagnostic.Severity >= CXDiagnosticSeverity.CXDiagnostic_Error)
            {
                diagnostic.Location.GetFileLocation(out CXFile file, out uint line, out uint column, out _);
                diagnostics.Add(DiagnosticCode.CD6001, new Location(file.Name.ToString(), (int)line, (int)column), new Note(null, diagnostic.Spelling.ToString()));
            }
        }

        return unit;
    }

    public static string LibclangVersion() => clang.getClangVersion().ToString();

    private static unsafe List<string> OpenedFiles(CXTranslationUnit unit, string synthetic)
    {
        var files = new SortedSet<string>(StringComparer.Ordinal);
        CXInclusionVisitor visitor = (file, _, _, _) =>
        {
            string name = new CXFile((IntPtr)file).Name.ToString();
            if (name.Length > 0 && name != synthetic)
            {
                files.Add(name);
            }
        };
        unit.GetInclusions(visitor, default);
        return [.. files];
    }

    private static List<CInclusion> Inclusions(CXTranslationUnit unit)
    {
        var inclusions = new List<CInclusion>();
        CXCursorVisitor visitor = (cursor, _, _) =>
        {
            if (cursor.kind == CXCursorKind.CXCursor_InclusionDirective && cursor.IncludedFile.Handle != IntPtr.Zero)
            {
                cursor.Location.GetFileLocation(out CXFile includer, out _, out _, out _);
                string? from = IsFromSynthetic(cursor) ? null : includer.Name.ToString();
                inclusions.Add(new CInclusion(from, cursor.Spelling.ToString(), cursor.IncludedFile.Name.ToString()));
            }

            return CXChildVisitResult.CXChildVisit_Continue;
        };
        unit.Cursor.VisitChildren(visitor, default);
        return inclusions;
    }

    private static List<CXCursor> TopLevel(CXTranslationUnit unit)
    {
        var cursors = new List<CXCursor>();
        CXCursorVisitor visitor = (cursor, _, _) =>
        {
            if (!IsFromSynthetic(cursor))
            {
                cursors.Add(cursor);
            }

            return CXChildVisitResult.CXChildVisit_Continue;
        };
        unit.Cursor.VisitChildren(visitor, default);
        return cursors;
    }

    private static bool IsFromSynthetic(CXCursor cursor)
    {
        cursor.Location.GetFileLocation(out CXFile file, out _, out _, out _);
        return file.Handle == IntPtr.Zero || Path.GetFileName(file.Name.ToString()) == SyntheticName;
    }

    private static IReadOnlyDictionary<string, string> TypedefNames(List<CXCursor> cursors)
    {
        var names = new Dictionary<string, string>();
        foreach (CXCursor cursor in cursors.Where(c => c.kind == CXCursorKind.CXCursor_TypedefDecl))
        {
            CXType underlying = cursor.TypedefDeclUnderlyingType.CanonicalType;
            if (underlying.kind is CXTypeKind.CXType_Record or CXTypeKind.CXType_Enum)
            {
                CXCursor target = underlying.Declaration;
                CXCursor definition = target.Definition.IsNull ? target : target.Definition;
                string usr = definition.Usr.ToString();
                string spelling = cursor.Spelling.ToString();
                if (!names.TryGetValue(usr, out string? current) || current.StartsWith('_') && !spelling.StartsWith('_'))
                {
                    names[usr] = spelling;
                }
            }
        }

        return names;
    }

    private static void ReadDeclaration(CXCursor cursor, ModuleBuilder builder, CTypeTranslator translator, Dictionary<string, string> unsupported, PendingAnnotations pending, DiagnosticBag diagnostics)
    {
        switch (cursor.kind)
        {
            case CXCursorKind.CXCursor_FunctionDecl:
                ReadFunction(cursor, builder, translator, unsupported, pending, diagnostics);
                break;
            case CXCursorKind.CXCursor_VarDecl when cursor.StorageClass != CX_StorageClass.CX_SC_Static:
                ReadVariable(cursor, builder, translator, unsupported, true);
                break;
            case CXCursorKind.CXCursor_VarDecl when cursor.Type.IsConstQualified || IsConstantArray(cursor):
                ReadVariable(cursor, builder, translator, unsupported, false);
                break;
            case CXCursorKind.CXCursor_TypedefDecl:
                AttachTypedefTags(cursor, pending, diagnostics);
                break;
            case CXCursorKind.CXCursor_StructDecl or CXCursorKind.CXCursor_UnionDecl or CXCursorKind.CXCursor_EnumDecl:
                TryTranslate(cursor.Type, translator);
                AttachTypeDoc(cursor, builder, translator, pending, diagnostics);
                break;
        }
    }

    public const string TypedefAttributeName = "c.typedef";
    public const string ReturnArgument = "return";
    private const string CallbackTypedefPrefix = "c.";
    private const string CallbackTypedefSuffix = ".typedef";
    private const string CallbackNameSuffix = ".name";
    private const string CallbackNameArgument = "value";

    public static (string Name, TypeId Type, IReadOnlyList<(string? Name, ConstId Value)> Arguments) TypedefAttribute(ModuleBuilder builder, string? argument, string typedef) =>
        (TypedefAttributeName, TypeId.None, [(argument, builder.TextConstant(typedef))]);

    private static void AttachTypedefTags(CXCursor cursor, PendingAnnotations pending, DiagnosticBag diagnostics)
    {
        string name = cursor.Spelling.ToString();
        pending.Typedefs.Add(name);
        if (DocComment.Of(cursor) is { } raw && pending.TakeComment(cursor, SiteKind.Typedef, name))
        {
            DocComment.ExtractTags(raw, SiteKind.Typedef, name, null, DocComment.LocationOf(cursor), pending, diagnostics, cursor);
        }
    }

    internal static bool HasParameters(CXCursor declarator) => DeclaratorParameters(declarator).Count > 0;

    internal static string? ParameterPath(CXCursor declarator, string path)
    {
        var positions = new List<string>();
        foreach (string step in path.Split(Annotator.CallbackSeparator))
        {
            List<CXCursor> parameters = DeclaratorParameters(declarator);
            int found = int.TryParse(step, NumberStyles.None, CultureInfo.InvariantCulture, out int position)
                ? position
                : parameters.FindIndex(parameter => parameter.Spelling.ToString() == step);
            if (found < 0 || found >= parameters.Count)
            {
                return null;
            }

            positions.Add(found.ToString(CultureInfo.InvariantCulture));
            declarator = parameters[found];
        }

        return string.Join(Annotator.CallbackSeparator, positions);
    }

    internal static IEnumerable<(string Name, TypeId Type, IReadOnlyList<(string? Name, ConstId Value)> Arguments)> CallbackParameterAttributes(ModuleBuilder builder, CXCursor declarator)
    {
        var typedefs = new List<(string, TypeId, IReadOnlyList<(string?, ConstId)>)>();
        var names = new List<(string, TypeId, IReadOnlyList<(string?, ConstId)>)>();
        AddCallbackParameterAttributes(builder, declarator, string.Empty, typedefs, names);
        return typedefs.Concat(names);
    }

    private static void AddCallbackParameterAttributes(
        ModuleBuilder builder,
        CXCursor declarator,
        string outer,
        List<(string, TypeId, IReadOnlyList<(string?, ConstId)>)> typedefs,
        List<(string, TypeId, IReadOnlyList<(string?, ConstId)>)> names)
    {
        List<CXCursor> parameters = DeclaratorParameters(declarator);
        for (int i = 0; i < parameters.Count; i++)
        {
            string key = outer + Annotator.CallbackMark + i.ToString(CultureInfo.InvariantCulture);
            if (TypedefOf(parameters[i].Type) is { } typedef)
            {
                typedefs.Add((CallbackTypedefPrefix + key + CallbackTypedefSuffix, TypeId.None, [(null, builder.TextConstant(typedef))]));
            }

            string name = parameters[i].Spelling.ToString();
            if (name.Length > 0)
            {
                names.Add((AnnotationVocabulary.Namespace + key + CallbackNameSuffix, TypeId.None, [(CallbackNameArgument, builder.TextConstant(name))]));
            }

            if (IsFunctionPointer(parameters[i].Type))
            {
                AddCallbackParameterAttributes(builder, parameters[i], key + Annotator.CallbackSeparator, typedefs, names);
            }
        }
    }

    private static bool IsFunctionPointer(CXType type)
    {
        CXType canonical = type.CanonicalType;
        return canonical.kind == CXTypeKind.CXType_Pointer && canonical.PointeeType.kind == CXTypeKind.CXType_FunctionProto;
    }

    private static List<CXCursor> DeclaratorParameters(CXCursor declarator)
    {
        List<CXCursor> parameters = ParametersOf(declarator);
        CXCursor? typedef = parameters.Count == 0 ? FunctionPointerTypedefOf(declarator.Type) : null;
        return typedef is { } declaration ? ParametersOf(declaration) : parameters;
    }

    internal static void RecordCallbackNames(CXCursor declarator, SiteKind kind, string owner, string member, PendingAnnotations pending)
    {
        List<CXCursor> parameters = DeclaratorParameters(declarator);

        var names = new List<string>();
        foreach (CXCursor parameter in parameters)
        {
            if (TypedefOf(parameter.Type) is { } typedef)
            {
                pending.CallbackTypedefs.Add(new CallbackTypedef(kind, owner, member, names.Count, typedef));
            }

            if (PointeeTypedefOf(parameter.Type) is { } pointee)
            {
                pending.PointeeTypedefs.Add(new PointeeTypedef(kind, owner, member, names.Count, pointee));
            }

            RecordCallbackNames(parameter, kind, owner, member + Annotator.CallbackSeparator + names.Count, pending);
            string name = parameter.Spelling.ToString();
            names.Add(name.Length > 0 ? name : "p" + names.Count);
        }

        if (names.Count > 0)
        {
            pending.CallbackNames[(owner, member)] = names;
        }
    }

    private static List<CXCursor> ParametersOf(CXCursor declarator)
    {
        var parameters = new List<CXCursor>();
        CXCursorVisitor visitor = (child, _, _) =>
        {
            if (child.kind == CXCursorKind.CXCursor_ParmDecl)
            {
                parameters.Add(child);
            }

            return CXChildVisitResult.CXChildVisit_Continue;
        };
        declarator.VisitChildren(visitor, default);
        return parameters;
    }

    private static CXCursor? FunctionPointerTypedefOf(CXType type)
    {
        CXType current = Unpointed(type);
        while (current.kind == CXTypeKind.CXType_Typedef)
        {
            CXCursor declaration = current.Declaration;
            current = Unpointed(declaration.TypedefDeclUnderlyingType);
            if (current.kind == CXTypeKind.CXType_FunctionProto)
            {
                return declaration;
            }
        }

        return null;
    }

    private static CXType Unpointed(CXType type)
    {
        CXType current = type.kind == CXTypeKind.CXType_Elaborated ? type.NamedType : type;
        if (current.kind == CXTypeKind.CXType_Pointer)
        {
            current = current.PointeeType;
        }

        return current.kind == CXTypeKind.CXType_Elaborated ? current.NamedType : current;
    }

    private static string? PointeeTypedefOf(CXType type)
    {
        return type.kind == CXTypeKind.CXType_Pointer ? TypedefOf(type.PointeeType) : null;
    }

    public static string? TypedefOf(CXType type)
    {
        CXType named = type.kind == CXTypeKind.CXType_Elaborated ? type.NamedType : type;
        return named.kind == CXTypeKind.CXType_Typedef ? named.Declaration.Spelling.ToString() : null;
    }

    private static void AttachTypeDoc(CXCursor cursor, ModuleBuilder builder, CTypeTranslator translator, PendingAnnotations pending, DiagnosticBag diagnostics)
    {
        string? raw = DocComment.Of(cursor);
        if (raw is null)
        {
            return;
        }

        TypeId type;
        try
        {
            type = translator.Translate(cursor.Type);
        }
        catch (UnsupportedTypeException)
        {
            return;
        }

        TypeNode node = builder.Module.Types[type.Index];
        Location where = DocComment.LocationOf(cursor);
        if (node.Kind == IrTypeKind.Struct)
        {
            string key = builder.Module.Text(builder.Module.Structs[node.A].Key);
            if (pending.TakeComment(cursor, SiteKind.Struct, key) && DocComment.ExtractTags(raw, SiteKind.Struct, key, null, where, pending, diagnostics) is { } doc)
            {
                builder.AddDoc(new StructId(node.A), doc);
            }
        }
        else if (node.Kind == IrTypeKind.Enum)
        {
            string key = builder.Module.Text(builder.Module.Enums[node.A].Key);
            if (pending.TakeComment(cursor, SiteKind.Enum, key) && DocComment.ExtractTags(raw, SiteKind.Enum, key, null, where, pending, diagnostics) is { } doc)
            {
                builder.AddDoc(new EnumId(node.A), doc);
            }
        }
    }

    private static void TryTranslate(CXType type, CTypeTranslator translator)
    {
        try
        {
            translator.Translate(type);
        }
        catch (UnsupportedTypeException)
        {
        }
    }

    private static void ReadFunction(CXCursor cursor, ModuleBuilder builder, CTypeTranslator translator, Dictionary<string, string> unsupported, PendingAnnotations pending, DiagnosticBag diagnostics)
    {
        string name = cursor.Spelling.ToString();
        if (builder.Module.FunctionsByKey.ContainsKey(name))
        {
            return;
        }

        Module module = builder.Module;
        var attributes = new List<string>();
        if (cursor.StorageClass == CX_StorageClass.CX_SC_Static)
        {
            attributes.Add(IrTypes.CStaticAttribute);
        }

        var parameters = new List<ParamDecl>();
        TypeId result;
        string? returnedTypedef = null;
        try
        {
            result = translator.TranslateByValue(cursor.ResultType);
            returnedTypedef = TypedefOf(cursor.ResultType);
            for (uint i = 0; i < (uint)cursor.NumArguments; i++)
            {
                CXCursor parameter = cursor.GetArgument(i);
                string parameterName = parameter.Spelling.ToString();
                TypeId parameterType = translator.TranslateByValue(parameter.Type);
                var declared = new List<(string Name, TypeId Type, IReadOnlyList<(string? Name, ConstId Value)> Arguments)>();
                if (TypedefOf(parameter.Type) is { } used)
                {
                    declared.Add(TypedefAttribute(builder, null, used));
                }

                if (builder.Module.Types[parameterType.Index].Kind == IrTypeKind.Fn)
                {
                    declared.AddRange(CallbackParameterAttributes(builder, parameter));
                }

                IdRange parameterAttributes = declared.Count > 0 ? builder.AddAttributes(declared) : default;
                if (PointeeTypedefOf(parameter.Type) is { } pointee)
                {
                    pending.PointeeTypedefs.Add(new PointeeTypedef(SiteKind.Function, name, null, (int)i, pointee));
                }

                RecordCallbackNames(parameter, SiteKind.Function, name, parameterName.Length > 0 ? parameterName : "p" + i, pending);
                parameters.Add(new ParamDecl(module.Intern(parameterName.Length > 0 ? parameterName : "p" + i), parameterType, ParamMode.Value, parameter.Type.IsRestrictQualified, false, parameterAttributes));
            }
        }
        catch (UnsupportedTypeException exception)
        {
            attributes.Add(UnsupportedAttribute);
            unsupported["function:" + name] = exception.Message;
            result = builder.Primitive(IrTypeKind.Void);
            parameters.Clear();
        }

        var origin = new Origin(OriginKind.CHeader, StringId.None, 0, StringId.None, module.Intern(name));
        FunctionId function = builder.DeclareFunction(name, name, SourceSpan.None, origin, parameters, cursor.IsVariadic, result, CallConv.Default, LinkageKind.Extern, null, attributes);
        if (returnedTypedef is not null)
        {
            Module current = builder.Module;
            current.Functions[function.Index] = current.Functions[function.Index] with { Attributes = builder.ExtendAttributes(current.Functions[function.Index].Attributes, [TypedefAttribute(builder, ReturnArgument, returnedTypedef)]) };
        }

        string? documented = attributes.Contains(UnsupportedAttribute)
            ? DocComment.Of(cursor)
            : DocComment.Of(cursor, SiteKind.Function, name, pending, diagnostics);
        if (documented is { } doc)
        {
            builder.AddDoc(function, doc);
        }
    }

    private static bool IsConstantArray(CXCursor cursor) =>
        cursor.Type.CanonicalType.kind == CXTypeKind.CXType_ConstantArray && cursor.Type.CanonicalType.IsConstQualified && cursor.IsDefinition;

    private static void ReadVariable(CXCursor cursor, ModuleBuilder builder, CTypeTranslator translator, Dictionary<string, string> unsupported, bool mutable)
    {
        string name = cursor.Spelling.ToString();
        if (builder.Module.GlobalsByKey.ContainsKey(name))
        {
            return;
        }

        TypeId type;
        try
        {
            type = translator.Translate(cursor.Type);
        }
        catch (UnsupportedTypeException exception)
        {
            unsupported["global:" + name] = exception.Message;
            return;
        }

        var origin = new Origin(OriginKind.CHeader, StringId.None, 0, StringId.None, builder.Module.Intern(name));
        GlobalId global = builder.DeclareGlobal(name, name, SourceSpan.None, origin, type, mutable, false, ConstId.None, LinkageKind.Extern, null);
        if (cursor.StorageClass == CX_StorageClass.CX_SC_Static)
        {
            Module current = builder.Module;
            current.Globals[global.Index] = current.Globals[global.Index] with { Attributes = builder.ExtendAttributes(current.Globals[global.Index].Attributes, [(IrTypes.CStaticAttribute, TypeId.None, [])]) };
        }

        if (DocComment.Of(cursor) is { } doc)
        {
            builder.AddDoc(global, doc);
        }
    }

    private static List<ImportedMacro> ReadMacros(CXIndex index, string source, string[] arguments, List<CXCursor> cursors, CTypeTranslator translator)
    {
        var names = new List<string>();
        foreach (CXCursor cursor in cursors)
        {
            if (cursor.kind == CXCursorKind.CXCursor_MacroDefinition && !cursor.IsMacroFunctionLike && !cursor.Spelling.ToString().StartsWith('_'))
            {
                names.Add(cursor.Spelling.ToString());
            }
        }

        if (names.Count == 0)
        {
            return [];
        }

        string probe = Path.Combine(Path.GetDirectoryName(source)!, "macros.c");
        var text = new StringBuilder(File.ReadAllText(source));
        foreach (string name in names)
        {
            text.Append("static const __typeof__(").Append(name).Append(") ").Append(MacroPrefix).Append(name).Append(" = (").Append(name).Append(");\n");
            text.Append("static const unsigned long long ").Append(AddressPrefix).Append(name).Append(" = (unsigned long long)(").Append(name).Append(");\n");
        }

        File.WriteAllText(probe, text.ToString());
        CXTranslationUnit_Flags flags = CXTranslationUnit_Flags.CXTranslationUnit_None;
        CXErrorCode code = CXTranslationUnit.TryParse(index, probe, arguments, [], flags, out CXTranslationUnit unit);
        var macros = new List<ImportedMacro>();
        if (code != CXErrorCode.CXError_Success)
        {
            return macros;
        }

        using (unit)
        {
            var pointers = new Dictionary<string, CXCursor>();
            var constantAddresses = new HashSet<string>();
            CXCursorVisitor visitor = (cursor, _, _) =>
            {
                string spelling = cursor.kind == CXCursorKind.CXCursor_VarDecl ? cursor.Spelling.ToString() : string.Empty;
                if (spelling.StartsWith(MacroPrefix, StringComparison.Ordinal))
                {
                    ImportedMacro? macro = Evaluate(cursor);
                    if (macro is not null)
                    {
                        macros.Add(macro);
                    }
                    else if (cursor.Type.CanonicalType.kind == CXTypeKind.CXType_Pointer)
                    {
                        pointers[spelling[MacroPrefix.Length..]] = cursor;
                    }
                }
                else if (spelling.StartsWith(AddressPrefix, StringComparison.Ordinal) && IsConstantInteger(cursor))
                {
                    constantAddresses.Add(spelling[AddressPrefix.Length..]);
                }

                return CXChildVisitResult.CXChildVisit_Continue;
            };
            unit.Cursor.VisitChildren(visitor, default);
            foreach ((string name, CXCursor cursor) in pointers.Where(pair => constantAddresses.Contains(pair.Key)).OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                TypeId type = translator.Translate(cursor.Type);
                macros.Add(new ImportedMacro(name, MacroKind.Address, cursor.Type.CanonicalType.Spelling.ToString(), 0, 0, string.Empty, type));
            }

            while (translator.PendingRecords.Count > 0)
            {
                CXCursor[] records = [.. translator.PendingRecords];
                translator.ClearPending();
                foreach (CXCursor record in records)
                {
                    translator.DefineRecord(record);
                }
            }
        }

        return macros;
    }

    private static bool IsConstantInteger(CXCursor cursor)
    {
        CXEvalResult result = cursor.Evaluate;
        if (result.Handle == IntPtr.Zero)
        {
            return false;
        }

        using (result)
        {
            return result.Kind == CXEvalResultKind.CXEval_Int;
        }
    }

    private static ImportedMacro? Evaluate(CXCursor cursor)
    {
        string name = cursor.Spelling.ToString()[MacroPrefix.Length..];
        CXEvalResult result = cursor.Evaluate;
        if (result.Handle == IntPtr.Zero)
        {
            return null;
        }

        using (result)
        {
            string cType = cursor.Type.CanonicalType.Spelling.ToString().Replace("const ", string.Empty, StringComparison.Ordinal).Trim();
            switch (result.Kind)
            {
                case CXEvalResultKind.CXEval_Int:
                    return new ImportedMacro(name, MacroKind.Integer, cType, result.IsUnsignedInt ? result.AsUnsigned : result.AsLongLong, 0, string.Empty);
                case CXEvalResultKind.CXEval_Float:
                    return new ImportedMacro(name, MacroKind.Float, cType, 0, result.AsDouble, string.Empty);
                case CXEvalResultKind.CXEval_StrLiteral:
                    return new ImportedMacro(name, MacroKind.Text, "char*", 0, 0, result.AsStr.ToString());
                default:
                    return null;
            }
        }
    }
}
