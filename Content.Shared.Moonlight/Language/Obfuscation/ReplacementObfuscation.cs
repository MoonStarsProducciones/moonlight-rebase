// SPDX-License-Identifier: MIT

using System.Text;
using Content.Common.Moonlight.Random;
using Content.Shared.Moonlight.Language.Systems;

namespace Content.Shared.Moonlight.Language.Obfuscation;

/// <summary>
/// Replaces the whole message with a deterministic entry from a replacement list.
/// </summary>
[DataDefinition]
public sealed partial class ReplacementObfuscation : ObfuscationMethod
{
    [DataField]
    public List<string> Replacement = [];

    public override void Obfuscate(StringBuilder builder, string message, LanguageSystem context, float ratio = 1f)
    {
        if (Replacement.Count == 0)
        {
            builder.Append(message);
            return;
        }

        var roundId = context?.RoundId ?? 0;
        var seed = DeterministicRandom.GetSeed(message, roundId);

        if (DeterministicRandom.NextFloat(ref seed) >= ratio)
        {
            builder.Append(message);
            return;
        }

        var index = DeterministicRandom.Next(ref seed, 0, Replacement.Count);
        builder.Append(Replacement[index]);
    }
}
