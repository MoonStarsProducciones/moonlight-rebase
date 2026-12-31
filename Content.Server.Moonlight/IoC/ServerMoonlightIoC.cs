// SPDX-License-Identifier: MIT

using Content.Shared.Moonlight.IoC;
using Robust.Shared.IoC;

namespace Content.Server.Moonlight.IoC;

internal static class ServerMoonlightIoC
{
    public static void Register(IDependencyCollection collection)
    {
        SharedMoonlightIoC.Register(collection);
    }
}
