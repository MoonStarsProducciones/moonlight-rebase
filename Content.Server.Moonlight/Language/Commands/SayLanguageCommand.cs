// SPDX-License-Identifier: MIT

using System.Linq;
using Content.Server.Chat.Systems;
using Content.Shared.Administration;
using Content.Shared.Chat;
using Content.Shared.Moonlight.Language;
using Content.Shared.Moonlight.Language.Systems;
using Robust.Shared.Console;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Server.Moonlight.Language.Commands;

[AnyCommand]
public sealed partial class SayLanguageCommand : LocalizedEntityCommands
{
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private LanguageSystem _language = default!;
    [Dependency] private IPrototypeManager _prototypeManager = default!;

    public override string Command => "saylang";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player is not { } player)
        {
            shell.WriteError(Loc.GetString("shell-cannot-run-command-from-server"));
            return;
        }

        if (player.Status != SessionStatus.InGame)
            return;

        if (player.AttachedEntity is not { Valid: true } entity)
        {
            shell.WriteError(Loc.GetString("shell-must-be-attached-to-entity"));
            return;
        }

        if (args.Length < 2)
        {
            shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
            return;
        }

        var message = string.Join(" ", args, startIndex: 1, count: args.Length - 1).Trim();
        if (string.IsNullOrEmpty(message))
            return;

        var requested = args[0].Trim();
        if (!_language.TryGetLanguage(requested, out var language))
        {
            shell.WriteError(Loc.GetString("language-command-unknown", ("language", requested)));
            return;
        }

        if (!_language.CanSpeak(entity, language))
        {
            shell.WriteError(Loc.GetString("language-command-cannot-speak", ("language", language.LocalizedName)));
            return;
        }

        _chat.TrySendInGameICMessage(entity, message, InGameICChatType.Speak, ChatTransmitRange.Normal, false, shell, player, languageId: language.ID);
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        if (args.Length != 1)
            return CompletionResult.Empty;

        var options = _prototypeManager.EnumeratePrototypes<LanguagePrototype>()
            .Select(proto => proto.ID)
            .Order();

        return CompletionResult.FromHintOptions(options, Loc.GetString("cmd-saylang-completion"));
    }
}
