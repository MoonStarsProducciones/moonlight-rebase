// SPDX-License-Identifier: MIT

using Content.Server.Moonlight.IoC;
using Robust.Shared.ContentPack;

namespace Content.Server.Moonlight.Entry;

public sealed partial class EntryPoint : GameServer
{
    public override void PreInit()
    {
        ServerMoonlightIoC.Register(Dependencies);
    }
}
