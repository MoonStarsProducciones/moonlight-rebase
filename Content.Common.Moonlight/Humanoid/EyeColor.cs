// SPDX-License-Identifier: LicenseRef-Starlight
// Ported from: https://github.com/MoonStarsProducciones/Moonlight-station/blob/1e029225214dfc5d415a3cea1532d734885f3181/Content.Shared/_Starlight/Humanoid/EyeColor.cs

namespace Content.Common.Moonlight.Humanoid;

public static class EyeColor
{
    public const float MaxShadekinBrightness = 0.251f;

    public static bool IsValidForShadekin(Color color)
    {
        var hsv = Color.ToHsv(color);
        return hsv.Z <= MaxShadekinBrightness;
    }

    public static Color EnsureValidForShadekin(Color color)
    {
        var hsv = Color.ToHsv(color);
        hsv.Z = Math.Clamp(hsv.Z, 0, MaxShadekinBrightness);
        return Color.FromHsv(hsv);
    }

    public static bool IsValid(EyeColorationMethod coloration, Color color)
    {
        return coloration switch
        {
            EyeColorationMethod.Shadekin => IsValidForShadekin(color),
            EyeColorationMethod.Default => true, // Let them put whatever color they like.
            _ => false,
        };
    }

    public static Color EnsureValid(EyeColorationMethod coloration, Color color)
    {
        return coloration switch
        {
            EyeColorationMethod.Shadekin => EnsureValidForShadekin(color),
            _ => color,
        };
    }
}

public enum EyeColorationMethod : byte
{
    Default = 0,
    Shadekin = 1,
}
