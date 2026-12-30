// SPDX-License-Identifier: MIT

using Robust.Shared.Enums;

namespace Content.Shared.IdentityManagement.Components;

public sealed partial class IdentityComponent
{
    public static string GetLocalizedGender(Gender gender)
    {
        return gender switch
        {
            Gender.Female => Loc.GetString("identity-gender-feminine"),
            Gender.Male => Loc.GetString("identity-gender-masculine"),
            _ => Loc.GetString("identity-gender-person"),
        };
    }
}
