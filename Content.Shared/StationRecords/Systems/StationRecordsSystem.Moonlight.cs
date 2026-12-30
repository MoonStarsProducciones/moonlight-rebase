// SPDX-License-Identifier: MIT

using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Localization;

namespace Content.Shared.StationRecords.Systems;

public sealed partial class StationRecordsSystem
{
    private bool MatchesSpecies(string speciesId, string filter)
    {
        if (speciesId.Contains(filter, StringComparison.OrdinalIgnoreCase))
            return true;

        if (ProtoMan.TryIndex<SpeciesPrototype>(speciesId, out var species))
            return Loc.GetString(species.Name).Contains(filter, StringComparison.CurrentCultureIgnoreCase);

        return false;
    }
}
