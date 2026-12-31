// SPDX-License-Identifier: MIT

using Content.Shared.Moonlight.Language.Systems;
using Content.Shared.Speech;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Shared.Moonlight.Language;

public static class LanguagePresentation
{
    public static string ResolveVerb(
        LanguagePrototype language,
        SpeechVerbPrototype speech,
        IRobustRandom random)
    {
        return language.SpeechOverride.SpeechVerbOverrides is { Count: > 0 } verbOverrides
            ? Loc.GetString(random.Pick(verbOverrides))
            : Loc.GetString(random.Pick(speech.SpeechVerbStrings));
    }

    public static string ResolveFontId(LanguagePrototype language, SpeechVerbPrototype speech)
    {
        return language.SpeechOverride.FontId ?? speech.FontId;
    }

    public static int ResolveFontSize(LanguagePrototype language, SpeechVerbPrototype speech)
    {
        return language.SpeechOverride.FontSize ?? speech.FontSize;
    }

    public static string AppendVisibleLanguageTag(string name, LanguagePrototype language)
    {
        if (!language.IsVisibleLanguage || string.IsNullOrEmpty(name))
            return name;

        var tag = Loc.GetString("chat-manager-language-prefix", ("language", FormattedMessage.EscapeText(language.ChatName)));
        return $"{name} {tag}";
    }

    public static bool HasStyleOverrides(LanguagePrototype language)
    {
        return language.SpeechOverride.Color is not null ||
               language.SpeechOverride.FontId is not null ||
               language.SpeechOverride.FontSize is not null ||
               language.IsVisibleLanguage ||
               language.SpeechOverride.SpeechVerbOverrides is { Count: > 0 } ||
               language.SpeechOverride.MessageWrapOverrides.Count > 0;
    }

    /// <summary>
    /// Default Language without any overrides must retain the existing single-pass chat/radio behavior.
    /// </summary>
    public static bool IsDefaultFastPath(LanguagePrototype language)
    {
        return language.ID == LanguageSystem.DefaultLanguage.Id && !HasStyleOverrides(language);
    }
}
