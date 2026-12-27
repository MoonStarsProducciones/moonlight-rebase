// SPDX-License-Identifier: MIT

using System.Text;
using Content.Common.Moonlight.Random;
using Content.Shared.Moonlight.Language.Systems;

namespace Content.Shared.Moonlight.Language.Obfuscation;

/// <summary>
/// Replaces each word with a deterministic sequence of replacement syllables while preserving delimiters.
/// </summary>
[DataDefinition]
public sealed partial class SyllableObfuscation : ObfuscationMethod
{
    [DataField]
    public int MinSyllables = 1;

    [DataField]
    public int MaxSyllables = 2;

    [DataField]
    public List<string> Replacement = [];

    public override void Obfuscate(StringBuilder builder, string message, LanguageSystem context, float ratio = 1f)
    {
        if (string.IsNullOrEmpty(message))
            return;

        if (Replacement.Count == 0)
        {
            builder.Append(message);
            return;
        }

        var minSyllables = Math.Max(0, MinSyllables);
        var maxSyllables = Math.Max(minSyllables, MaxSyllables);
        var roundId = context?.RoundId ?? 0;

        var index = 0;
        while (index < message.Length)
        {
            var current = message[index];
            if (IsDelimiter(current))
            {
                builder.Append(current);
                index++;
                continue;
            }

            var start = index;
            while (index < message.Length && !IsDelimiter(message[index]))
                index++;

            var word = message[start..index];
            var seed = DeterministicRandom.GetSeed(word.ToLowerInvariant(), roundId);
            var syllables = DeterministicRandom.Next(ref seed, minSyllables, maxSyllables + 1);

            for (var i = 0; i < syllables; i++)
            {
                var replacementIndex = DeterministicRandom.Next(ref seed, 0, Replacement.Count);
                builder.Append(Replacement[replacementIndex]);
            }
        }
    }

    private static bool IsDelimiter(char c)
    {
        return char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsSymbol(c);
    }
}
