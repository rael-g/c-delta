using System;

namespace Std;

/// <summary>Options of <c>Split</c>.</summary>
[Flags]
public enum StringSplitOptions
{
    /// <summary>No option.</summary>
    None = 0,
    /// <summary>Leaves out empty parts.</summary>
    RemoveEmptyEntries = 1,
    /// <summary>Trims white space from each part.</summary>
    TrimEntries = 2,
}

static class StringSplitOptionsTests
{
    [Test]
    static Result TheFlagsCombine()
    {
        Assert.Equal(0, (int)StringSplitOptions.None).Try();
        Assert.Equal(1, (int)StringSplitOptions.RemoveEmptyEntries).Try();
        Assert.Equal(2, (int)StringSplitOptions.TrimEntries).Try();
        StringSplitOptions both = StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries;
        return Assert.Equal(3, (int)both);
    }
}
