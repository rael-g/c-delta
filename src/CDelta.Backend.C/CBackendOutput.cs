namespace CDelta.Backend.C;

public readonly record struct CBackendOutput(string Program, string? Libc, string? Header = null, string? Functions = null, DebugFormatters? Formatters = null);
