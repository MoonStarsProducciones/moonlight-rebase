// SPDX-License-Identifier: MIT

namespace Content.Shared.Moonlight.LightExposure;

/// <summary>
/// Raised on an entity after each light exposure scan.
/// </summary>
[ByRefEvent]
public readonly record struct LightExposureUpdatedEvent
{
    /// <summary>
    /// The measured light exposure for this scan.
    /// </summary>
    public float LightExposure { get; }

    public LightExposureUpdatedEvent(float lightExposure)
    {
        LightExposure = lightExposure;
    }
}
