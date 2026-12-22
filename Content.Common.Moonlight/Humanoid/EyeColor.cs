using System;
using Robust.Shared.Maths;

namespace Content.Common.Moonlight.Humanoid;

public static class EyeColor
{
    public const float ShadekinBrightness = 0.251f;

    public static bool IsValidForShadekin(Color color)
    {
        var hsv = Color.ToHsv(color);
        return hsv.Z <= ShadekinBrightness;
    }

    public static Color EnsureValidForShadekin(Color color)
    {
        var hsv = Color.ToHsv(color);
        hsv.Z = Math.Clamp(hsv.Z, 0, ShadekinBrightness);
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

/// <summary>
/// Method of eyes coloration used by the species.
/// </summary>
public enum EyeColorationMethod : byte
{
    Default = 0,
    Shadekin = 1,
}
