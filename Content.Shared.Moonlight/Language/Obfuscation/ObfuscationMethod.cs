// SPDX-License-Identifier: MIT

using System.Text;
using Content.Shared.Moonlight.Language.Systems;

namespace Content.Shared.Moonlight.Language.Obfuscation;

/// <summary>
/// Base data definition for language obfuscation methods.
/// </summary>
[ImplicitDataDefinitionForInheritors]
public abstract partial class ObfuscationMethod
{
    /// <summary>
    /// Appends the obfuscated form of <paramref name="message"/> to <paramref name="builder"/>.
    /// </summary>
    public abstract void Obfuscate(StringBuilder builder, string message, LanguageSystem context, float ratio = 1f);

    /// <summary>
    /// Convenience overload returning the obfuscated message as a string.
    /// </summary>
    public string Obfuscate(string message, LanguageSystem context, float ratio = 1f)
    {
        var builder = new StringBuilder(message.Length);
        Obfuscate(builder, message, context, ratio);
        return builder.ToString();
    }

    /// <summary>
    /// Convenience overload for tests and tools that do not have a system context.
    /// </summary>
    public string Obfuscate(string message)
    {
        var builder = new StringBuilder(message.Length);
        Obfuscate(builder, message, null!, 1f);
        return builder.ToString();
    }
}
