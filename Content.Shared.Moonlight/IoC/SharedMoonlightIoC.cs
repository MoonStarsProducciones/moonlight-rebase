using System;
using Robust.Shared.IoC;

namespace Content.Shared.Moonlight.IoC;

public static class SharedMoonlightIoC
{
    public static void Register(IDependencyCollection deps)
    {
        ArgumentNullException.ThrowIfNull(deps);
    }
}
