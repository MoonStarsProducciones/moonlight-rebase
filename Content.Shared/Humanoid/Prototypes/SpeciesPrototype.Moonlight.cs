// SPDX-License-Identifier: LicenseRef-Starlight
// Ported from: https://github.com/MoonStarsProducciones/Moonlight-station/blob/1e029225214dfc5d415a3cea1532d734885f3181/Content.Shared/Humanoid/Prototypes/SpeciesPrototype.Moonlight.cs

using Content.Common.Moonlight.Humanoid;

namespace Content.Shared.Humanoid.Prototypes;

public sealed partial class SpeciesPrototype
{
    [DataField]
    public EyeColorationMethod EyeColoration { get; private set; } = EyeColorationMethod.Default;
}
