using CDelta.Ir;

namespace CDelta.Core.Comptime;

public interface IComptimeHost
{
    Body? BodyOf(FunctionId function);

    void EnsureGlobal(GlobalId global);

    GlobalId EmbeddedFile(string path, SourceSpan span);

    IReadOnlyList<TypeId> TypeArgumentsOf(StructId structure);
}
