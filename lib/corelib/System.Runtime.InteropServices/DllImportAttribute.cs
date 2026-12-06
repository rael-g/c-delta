using System;

namespace System.Runtime.InteropServices;

/// <summary>Declares a <c>static extern</c> method as a C function from a library that the build links statically or dynamically.</summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
public sealed class DllImportAttribute : Attribute
{
    /// <summary>The C name of the function, when it differs from the method's name.</summary>
    public string EntryPoint;
    /// <summary>The character set; it has no effect on bytes.</summary>
    public CharSet CharSet;
    /// <summary>Accepted for compatibility; it has no effect.</summary>
    public bool SetLastError;
    /// <summary>Accepted for compatibility; it has no effect.</summary>
    public bool PreserveSig;
    /// <summary>Accepted for compatibility; it has no effect.</summary>
    public bool BestFitMapping;
    /// <summary>Accepted for compatibility; it has no effect.</summary>
    public bool ThrowOnUnmappableChar;
    /// <summary>The calling convention of the function.</summary>
    public CallingConvention CallingConvention;

    /// <summary>Names the library <c>dllName</c>.</summary>
    public DllImportAttribute(string dllName)
    {
    }

    /// <summary>The name of the library.</summary>
    public string Value => null;
}
