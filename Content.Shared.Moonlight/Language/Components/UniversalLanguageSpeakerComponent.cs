// SPDX-License-Identifier: MIT

using Robust.Shared.GameStates;

namespace Content.Shared.Moonlight.Language.Components;

/// <summary>
/// Marks an entity as able to understand every language.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class UniversalLanguageSpeakerComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool Enabled = true;
}
