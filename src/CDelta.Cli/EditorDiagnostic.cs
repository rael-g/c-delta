namespace CDelta.Cli;

internal readonly record struct EditorDiagnostic(string Path, int Line, int Column, int Severity, string Code, string Message);
