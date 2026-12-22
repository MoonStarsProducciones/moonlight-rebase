using Content.Shared.Alert;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.Moonlight.Shadekin;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
[AutoGenerateComponentState(raiseAfterAutoHandleState: true, fieldDeltas: true)]
public sealed partial class ShadekinComponent : Component
{
    [DataField]
    public ProtoId<AlertPrototype> ShadekinAlert = "Shadekin";

    [ViewVariables(VVAccess.ReadOnly), AutoNetworkedField]
    public ShadekinLightExposureState CurrentLightExposureState = ShadekinLightExposureState.Normal;

    [ViewVariables(VVAccess.ReadOnly), DataField(required: true)]
    public SortedDictionary<FixedPoint2, ShadekinLightExposureState> LightExposureThresholds = [];

    [DataField]
    public TimeSpan UpdateLightExposureCooldown = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoPausedField]
    [ViewVariables(VVAccess.ReadOnly)]
    public TimeSpan NextLightExposureUpdate;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer))]
    [AutoPausedField]
    [ViewVariables(VVAccess.ReadOnly)]
    public TimeSpan NextLightExposureStateEffect;
}

[Serializable, NetSerializable]
public enum ShadekinLightExposureState : byte
{
    Dark = 0,
    Low = 1,
    Normal = 2,
    High = 3,
    Dangerous = 4,
}

public sealed partial class ShadekinAlertEvent : BaseAlertEvent;
