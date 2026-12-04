using CDelta;
using Std;

static class Program
{
    static Result<int?, AllocError> A() { int? v = null; return v; }
    static Result<int?, AllocError> B() { int? v = 3; return v; }
    static Result<int?, AllocError> C() => AllocError.OutOfMemory;

    static int Main()
    {
        if (A().Value.HasValue) return 1;
        if (B().Value.Value != 3) return 2;
        return C().IsError ? 0 : 3;
    }
}
