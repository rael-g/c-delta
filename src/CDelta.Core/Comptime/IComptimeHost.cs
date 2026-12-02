using CDelta.Ir;

namespace CDelta.Core.Comptime;

public interface IComptimeHost
{
    Body? BodyOf(FunctionId function);

    void EnsureGlobal(GlobalId global);

    string? EmbeddedFile(string path, SourceSpan span);
}
