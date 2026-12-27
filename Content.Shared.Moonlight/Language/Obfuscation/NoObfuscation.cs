// SPDX-License-Identifier: MIT

using System.Text;
using Content.Shared.Moonlight.Language.Systems;

namespace Content.Shared.Moonlight.Language.Obfuscation;

/// <summary>
/// Meaning the language using this method will not be obfuscated (wow!).
/// </summary>
[DataDefinition]
public sealed partial class NoObfuscation : ObfuscationMethod
{
    public override void Obfuscate(StringBuilder builder, string message, LanguageSystem context, float ratio = 1f)
    {
        builder.Append(message);
    }
}
