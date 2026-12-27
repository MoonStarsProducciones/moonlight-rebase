// SPDX-License-Identifier: MIT

using Content.Shared.Moonlight.Language.Obfuscation;
using Robust.Shared.Prototypes;

namespace Content.Shared.Moonlight.Language;

/// <summary>
/// Defines a language that entities can speak and understand, including its speech styling and obfuscation.
/// </summary>
[Prototype]
public sealed partial class LanguagePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Styling and speech requirements applied while speaking this language.
    /// </summary>
    [DataField("speech")]
    public SpeechOverrideInfo SpeechOverride = new();

    /// <summary>
    /// Method used to obfuscate messages for listeners that do not understand this language.
    /// </summary>
    [DataField(required: true)]
    public ObfuscationMethod Obfuscation = new NoObfuscation();

    /// <summary>
    /// Whether this language includes its chat name next to speaker names in chat.
    /// </summary>
    [DataField("isVisibleLanguage")]
    public bool IsVisibleLanguage;

    /// <summary>
    /// Optional chat prefix (used with <c>+</c>, e.g. <c>+mar</c>) to speak one message in this language.
    /// </summary>
    [DataField("chatPrefix")]
    public string? ChatPrefix;

    public string LocalizedName => Loc.GetString($"language-{ID}-name");

    public string LocalizedDescription => Loc.GetString($"language-{ID}-description");

    public string ChatName => Loc.GetString($"chat-language-{ID}-name");

    public SpeechOverrideInfo Speech => SpeechOverride;
}
