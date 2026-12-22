using System;
using System.Collections.Generic;
using Content.Shared.Alert;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Moonlight.Shadekin;

[RegisterComponent, NetworkedComponent]
[AutoGenerateComponentState(raiseAfterAutoHandleState: true, fieldDeltas: true)]
public sealed partial class ShadekinComponent : Component
{
    [DataField]
    public ProtoId<AlertPrototype> ShadekinAlert = "Shadekin";

    [ViewVariables(VVAccess.ReadOnly), AutoNetworkedField]
    public ShadekinState CurrentState = ShadekinState.Normal;

    [ViewVariables(VVAccess.ReadOnly), DataField(required: true)]
    public SortedDictionary<FixedPoint2, ShadekinState> Thresholds = [];

    [DataField]
    public TimeSpan UpdateCooldown = TimeSpan.FromSeconds(1);

    [ViewVariables(VVAccess.ReadOnly)]
    public TimeSpan NextUpdate;

    [ViewVariables(VVAccess.ReadOnly)]
    public TimeSpan NextEffect;
}

[Serializable, NetSerializable]
public enum ShadekinState : byte
{
    Dark = 0,
    Low = 1,
    Normal = 2,
    High = 3,
    Dangerous = 4,
}

public sealed partial class ShadekinAlertEvent : BaseAlertEvent;
