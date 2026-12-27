// SPDX-License-Identifier: MIT

using Content.Shared.Moonlight.Language.Systems;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Moonlight.Language.Components;

/// <summary>
/// Marks an entity as able to speak and understand languages.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(fieldDeltas: true, raiseAfterAutoHandleState: true)]
public sealed partial class LanguageSpeakerComponent : Component
{
    [DataField, AutoNetworkedField]
    public ProtoId<LanguagePrototype> CurrentLanguage = LanguageSystem.DefaultLanguage;

    [DataField, AutoNetworkedField]
    public List<ProtoId<LanguagePrototype>> Speaks = [];

    [DataField, AutoNetworkedField]
    public List<ProtoId<LanguagePrototype>> Understands = [];

    /// <summary>
    /// Runtime effective spoken languages: intrinsic <see cref="Speaks"/> plus active grants.
    /// </summary>
    [AutoNetworkedField]
    public List<ProtoId<LanguagePrototype>> EffectiveSpeaks = [];

    /// <summary>
    /// Runtime effective understood languages: intrinsic <see cref="Understands"/> plus active grants.
    /// </summary>
    [AutoNetworkedField]
    public List<ProtoId<LanguagePrototype>> EffectiveUnderstands = [];

    public override bool SendOnlyToOwner => true;
}
