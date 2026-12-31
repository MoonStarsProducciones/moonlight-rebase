// SPDX-License-Identifier: LicenseRef-Starlight
// Ported from: https://github.com/MoonStarsProducciones/Moonlight-station/blob/1e029225214dfc5d415a3cea1532d734885f3181/Content.Moonlight.Shared/Shadekin/ShadekinComponent.cs

using Robust.Shared.Serialization;

namespace Content.Shared.Moonlight.Shadekin;

[Serializable, NetSerializable]
public enum ShadekinLightExposureState : byte
{
    Dark = 0,
    Low = 1,
    Normal = 2,
    High = 3,
    Dangerous = 4,
}
