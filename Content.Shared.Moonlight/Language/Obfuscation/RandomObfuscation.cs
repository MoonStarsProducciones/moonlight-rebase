// SPDX-License-Identifier: MIT

using System.Text;
using Content.Common.Moonlight.Random;
using Content.Shared.Moonlight.Language.Systems;

namespace Content.Shared.Moonlight.Language.Obfuscation;

/// <summary>
/// Replaces letters and digits with random uppercase letters and digits, preserving other characters.
/// </summary>
[DataDefinition]
public sealed partial class RandomObfuscation : ObfuscationMethod
{
    private const string Chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    public override void Obfuscate(StringBuilder builder, string message, LanguageSystem context, float ratio = 1f)
    {
        if (string.IsNullOrEmpty(message))
            return;

        var roundId = context?.RoundId ?? 0;
        var seed = DeterministicRandom.GetSeed(message, roundId);

        foreach (var character in message)
        {
            var upper = char.ToUpperInvariant(character);
            if (Chars.IndexOf(upper) >= 0)
            {
                var index = DeterministicRandom.Next(ref seed, 0, Chars.Length);
                builder.Append(Chars[index]);
            }
            else
            {
                builder.Append(character);
            }
        }
    }
}
