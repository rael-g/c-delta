using CDelta.Ir;

namespace CDelta.Core.Comptime;

public interface IComptimeHost
{
    Body? BodyOf(FunctionId function);

    void EnsureGlobal(GlobalId global);

    GlobalId EmbeddedFile(string path, SourceSpan span);

    IReadOnlyList<TypeId> TypeArgumentsOf(StructId structure);

    /// <summary>Whether a struct is a construction of a generic struct named without type arguments.</summary>
    bool Constructs(StructId open, StructId made);

    IReadOnlyList<ReflectedMethod> MethodsOf(StructId structure);

    IReadOnlyList<TypeId> InterfaceArgumentsOf(InterfaceId contract) => [];

    IReadOnlyList<TypeId> InterfacesOf(TypeId type) => [];

    IReadOnlyList<ReflectedMethod> GenericMethodsOf(TypeId type) => [];

    IReadOnlyList<ReflectedMethod> ConstructorsOf(StructId structure) => [];

    IReadOnlyList<ReflectedMethod> InterfaceMethodsOf(InterfaceId contract) => [];

    IReadOnlyList<ReflectedProperty> PropertiesOf(TypeId type) => [];

    IReadOnlyList<int> FieldVisibilityOf(StructId structure) => [];

    IReadOnlyList<(int Index, ReflectedMethod Method)>? Implementation(TypeId type, TypeId contract);

    FunctionId Bind(StructId declaring, int method, TypeId delegateType, SourceSpan span);

    void Unbound(SourceSpan span);

    bool IsConstructed(StructId structure);

    IReadOnlyList<Reference> References(TypeId type);

    IReadOnlyList<Reference> References(StructId declaring, int method);
}
