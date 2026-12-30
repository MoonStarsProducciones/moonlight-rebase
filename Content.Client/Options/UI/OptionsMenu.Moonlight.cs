// SPDX-License-Identifier: MIT

using Content.Shared.Localizations;

namespace Content.Client.Options.UI;

public sealed partial class OptionsMenu
{
    [Dependency] private ContentLocalizationManager _contentLoc = default!;

    private void InitializeMoonlightOptionsMenu()
    {
        _contentLoc.CultureChanged += OnMoonlightCultureChanged;
    }

    private void OnMoonlightCultureChanged()
    {
        if (Disposed)
            return;

        Close();
        Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _contentLoc.CultureChanged -= OnMoonlightCultureChanged;

        base.Dispose(disposing);
    }
}
