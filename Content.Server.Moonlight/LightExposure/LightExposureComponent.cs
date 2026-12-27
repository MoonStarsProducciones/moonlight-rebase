// SPDX-License-Identifier: MIT

using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server.Moonlight.LightExposure;

/// <summary>
/// Tracks the measured light exposure of an entity and schedules periodic scans.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
[Access(typeof(LightExposureSystem))]
public sealed partial class LightExposureComponent : Component
{
    /// <summary>
    /// How often light exposure is recalculated.
    /// </summary>
    [DataField]
    public TimeSpan UpdateCooldown = TimeSpan.FromSeconds(1);

    /// <summary>
    /// The next time light exposure is recalculated.
    /// </summary>
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoPausedField]
    [ViewVariables(VVAccess.ReadOnly)]
    public TimeSpan NextUpdate;

    /// <summary>
    /// The light exposure measured by the most recent scan.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public float CurrentLightExposure;

    /// <summary>
    /// Early-exit cap for periodic scans.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public float MaxTrackedExposure = float.PositiveInfinity;
}
