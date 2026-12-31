// SPDX-License-Identifier: MIT

using Robust.Shared.ContentPack;

namespace Content.Shared.Moonlight.Entry;

public sealed partial class EntryPoint : GameShared
{
    public override void PreInit()
    {
        Dependencies.InjectDependencies(this);
    }
}
