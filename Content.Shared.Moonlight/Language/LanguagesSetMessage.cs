// SPDX-License-Identifier: MIT

using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Moonlight.Language;

/// <summary>
/// Client-to-server request to switch the sender's current spoken language.
/// </summary>
[Serializable, NetSerializable]
public sealed class LanguagesSetMessage : EntityEventArgs
{
    public readonly ProtoId<LanguagePrototype> CurrentLanguage;

    public LanguagesSetMessage(ProtoId<LanguagePrototype> currentLanguage)
    {
        CurrentLanguage = currentLanguage;
    }
}
