// SPDX-License-Identifier: MIT

using Content.Client.Moonlight.IoC;
using Robust.Shared.ContentPack;

namespace Content.Client.Moonlight.Entry;

public sealed partial class EntryPoint : GameClient
{
    public override void PreInit()
    {
        ClientMoonlightIoC.Register(Dependencies);
    }
}
