// SPDX-License-Identifier: MIT

using Content.Shared.Guidebook;
using Content.Shared.Localizations;
using Robust.Shared.ContentPack;
using Robust.Shared.Localization;
using Robust.Shared.Utility;

namespace Content.Client.Guidebook;

public sealed partial class DocumentParsingManager
{
    [Dependency] private ILocalizationManager _localization = default!;

    public ResPath ResolveGuidePath(ResPath path)
    {
        var culture = _localization.DefaultCulture;
        if (culture == null || culture.Name == ContentLocalizationManager.FallbackCultureName)
            return path;

        const string guideMarker = "/Guidebook/";
        var canonical = path.CanonPath;
        var markerIndex = canonical.IndexOf(guideMarker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
            return path;

        var insertAt = markerIndex + guideMarker.Length;
        var localized = new ResPath($"{canonical[..insertAt]}{culture.Name}/{canonical[insertAt..]}");
        return _resourceManager.ContentFileExists(localized) ? localized : path;
    }

    public string ReadGuideText(GuideEntry entry)
    {
        using var file = _resourceManager.ContentFileReadText(ResolveGuidePath(entry.Text));
        return file.ReadToEnd();
    }
}
