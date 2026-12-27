// SPDX-License-Identifier: MIT

using System.Linq;
using Content.Shared.Administration;
using Content.Shared.Moonlight.Language;
using Content.Shared.Moonlight.Language.Components;
using Content.Shared.Moonlight.Language.Systems;
using Robust.Shared.Console;
using Robust.Shared.Prototypes;

namespace Content.Server.Moonlight.Language.Commands;

[AnyCommand]
public sealed partial class LanguageCommand : LocalizedEntityCommands
{
    [Dependency] private LanguageSystem _language = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;

    public override string Command => "language";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player?.AttachedEntity is not { Valid: true } entity)
        {
            shell.WriteError(Loc.GetString("shell-must-be-attached-to-entity"));
            return;
        }

        Entity<LanguageSpeakerComponent?> speaker = (entity, null);

        if (args.Length == 0)
        {
            var current = _language.GetLanguage(speaker);
            var spoken = _language.GetSpokenLanguages(speaker)
                .Select(id => _prototypeManager.TryIndex(id, out LanguagePrototype? proto) ? proto.LocalizedName : id.Id);

            shell.WriteLine(Loc.GetString("language-command-current", ("language", current.LocalizedName)));
            shell.WriteLine(Loc.GetString("language-command-list", ("languages", string.Join(", ", spoken))));
            return;
        }

        if (args.Length > 1)
        {
            shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
            return;
        }

        var requested = args[0].Trim();
        if (!_language.TryGetLanguage(requested, out var language))
        {
            shell.WriteError(Loc.GetString("language-command-unknown", ("language", requested)));
            return;
        }

        if (!_language.CanSpeak(speaker, language) || !_language.SetLanguage(speaker, language))
        {
            shell.WriteError(Loc.GetString("language-command-cannot-speak", ("language", language.LocalizedName)));
            return;
        }

        shell.WriteLine(Loc.GetString("language-command-set", ("language", language.LocalizedName)));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length != 1)
            return CompletionResult.Empty;

        var options = _prototypeManager.EnumeratePrototypes<LanguagePrototype>()
            .Select(proto => proto.ID)
            .Order();

        return CompletionResult.FromHintOptions(options, Loc.GetString("cmd-language-completion"));
    }
}
