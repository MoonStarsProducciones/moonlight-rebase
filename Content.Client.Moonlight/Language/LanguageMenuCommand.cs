// SPDX-License-Identifier: MIT

using Content.Shared.Administration;
using Content.Shared.Moonlight.Language;
using Robust.Shared.Console;
using Robust.Shared.IoC;

namespace Content.Client.Moonlight.Language;

[AnyCommand]
public sealed class LanguageMenuCommand : LocalizedCommands
{
    public override string Command => "languages";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        IoCManager.Resolve<ILanguageMenuController>().Toggle();
    }
}
