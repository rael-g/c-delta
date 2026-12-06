namespace System.Runtime.InteropServices;

/// <summary>Marks a method that C calls, so that <c>&amp;Method</c> converts to an unmanaged function pointer.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class UnmanagedCallersOnlyAttribute : Attribute
{
    /// <summary>The calling conventions, as types such as <c>CallConvCdecl</c>, when not the target's default.</summary>
    public Type[] CallConvs;
}
