// SPDX-License-Identifier: MIT

using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Shared.Moonlight.Language.Components;

/// <summary>
/// Gives languages to the entity that uses this component.
/// </summary>
[RegisterComponent]
public sealed partial class LanguageGrantComponent : Component
{
    [DataField]
    public List<ProtoId<LanguagePrototype>> Speaks = [];

    [DataField]
    public List<ProtoId<LanguagePrototype>> Understands = [];

    [DataField]
    public bool Enabled = true;
}
