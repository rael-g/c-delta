namespace CDelta;

using System;

/// <summary>Imports C headers into a static partial class.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class ImportAttribute : Attribute
{
    /// <summary>Imports the given <c>headers</c>.</summary>
    public ImportAttribute(params string[] headers)
    {
    }

    /// <summary>Macros defined before the headers are parsed, as <c>NAME</c> or <c>NAME=value</c>.</summary>
    public string[] Defines { get; set; }

    /// <summary>Extra include directories, relative to the project.</summary>
    public string[] IncludeDirs { get; set; }

    /// <summary>The C name prefixes to keep; everything else in the headers is skipped.</summary>
    public string[] Only { get; set; }

    /// <summary>The namespace that receives the idiomatic projection of the import.</summary>
    public string Project { get; set; }
}
