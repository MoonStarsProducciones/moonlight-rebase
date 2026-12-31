// SPDX-License-Identifier: MIT

using Content.Client.Moonlight.Language;
using Content.Shared.Moonlight.IoC;
using Content.Shared.Moonlight.Language;
using Robust.Shared.IoC;

namespace Content.Client.Moonlight.IoC;

internal static class ClientMoonlightIoC
{
    public static void Register(IDependencyCollection collection)
    {
        SharedMoonlightIoC.Register(collection);
        collection.Register<ILanguageMenuController, LanguageMenuController>();
    }
}
