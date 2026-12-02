using System;

namespace CDelta;

[AttributeUsage(AttributeTargets.Method)]
public sealed class ComptimeQuotaAttribute : Attribute
{
    public ComptimeQuotaAttribute(int branches)
    {
    }
}
