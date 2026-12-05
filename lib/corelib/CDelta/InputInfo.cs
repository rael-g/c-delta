using System;

namespace CDelta;

public readonly struct InputInfo
{
    public readonly ReadOnlySpan<byte> Path;

    public readonly ReadOnlySpan<byte> Contents;
}
