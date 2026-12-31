// SPDX-License-Identifier: MIT

using Robust.Shared.Configuration;

namespace Content.Shared.CCVar;

public sealed partial class CCVars
{
    public static readonly CVarDef<string> EnforcedCulture =
        CVarDef.Create("loc.enforced_culture", string.Empty, CVar.SERVER | CVar.REPLICATED);
}
