// SPDX-License-Identifier: MIT

namespace Content.Shared.Moonlight.Language;

/// <summary>
/// Client-side seam the upstream top menu bar can resolve through IoC. No need to reference other projects.
/// </summary>
public interface ILanguageMenuController
{
    void LoadButton();
    void UnloadButton();
    void Toggle();
}
