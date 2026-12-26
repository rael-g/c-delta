namespace CDelta.Backend.C;

public readonly record struct BackendOptions(bool LineDirectives, bool LinkLibC, bool SharedLibrary = false, string PackageName = "", IReadOnlyDictionary<string, int>? DependencyMajors = null, bool StackTraces = false, bool FrameCapture = true, bool DebugSymbols = false, IReadOnlyDictionary<string, ImplementedDeclaration>? Implemented = null, IReadOnlyDictionary<string, string>? HeaderSpellings = null);
