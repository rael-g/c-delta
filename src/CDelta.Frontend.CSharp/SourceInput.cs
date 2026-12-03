namespace CDelta.Frontend.CSharp;

public readonly record struct SourceInput(string FullPath, string DisplayPath, string Text, bool IsDependency = false);
