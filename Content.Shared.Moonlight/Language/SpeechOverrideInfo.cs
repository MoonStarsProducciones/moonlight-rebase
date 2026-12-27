// SPDX-License-Identifier: MIT

using Content.Shared.Chat;
using Robust.Shared.Maths;

namespace Content.Shared.Moonlight.Language;

/// <summary>
/// Speech styling overrides applied to messages spoken in a language.
/// </summary>
[DataDefinition]
public sealed partial class SpeechOverrideInfo
{
    /// <summary>
    /// Optional color used for the spoken message body.
    /// </summary>
    [DataField]
    public Color? Color;

    /// <summary>
    /// Optional font prototype ID used for the spoken message body.
    /// </summary>
    [DataField]
    public string? FontId;

    /// <summary>
    /// Optional font size used for the spoken message body.
    /// </summary>
    [DataField]
    public int? FontSize;

    /// <summary>
    /// Whether speech accents and other <c>TransformSpeechEvent</c> handlers should run.
    /// </summary>
    [DataField]
    public bool RequireSpeech = true;

    /// <summary>
    /// Optional speech verb localization keys used instead of the entity's normal speech verb.
    /// </summary>
    [DataField]
    public List<LocId>? SpeechVerbOverrides;

    /// <summary>
    /// Optional chat wrapper localization overrides per speech type (e.g. sign-language wrappers).
    /// </summary>
    [DataField]
    public Dictionary<InGameICChatType, LocId> MessageWrapOverrides = [];
}
