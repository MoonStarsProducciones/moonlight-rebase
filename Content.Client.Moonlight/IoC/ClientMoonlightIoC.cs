// SPDX-License-Identifier: MIT

using Content.Shared.Moonlight.IoC;
using Robust.Shared.IoC;

namespace Content.Client.Moonlight.IoC;

internal static class ClientMoonlightIoC
{
    public static void Register(IDependencyCollection collection)
    {
        SharedMoonlightIoC.Register(collection);
    }
}
