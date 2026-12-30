// SPDX-License-Identifier: MIT

using System.Globalization;

namespace Content.Server.Silicons.Laws;

public sealed partial class IonLawLocalizationSystem
{
    private void SetupFallbackLocalization()
    {
        // Moonlight - This system is hardcoded
        var fallbackCulture = new CultureInfo("en-US");

        Loc.AddFunction(fallbackCulture, "ION-NUMBER-BASE", _ => GetIonLawValue("ION-NUMBER-BASE"));
        Loc.AddFunction(fallbackCulture, "ION-NUMBER-MOD", _ => GetIonLawValue("ION-NUMBER-MOD"));
        Loc.AddFunction(fallbackCulture, "ION-ADJECTIVE", _ => GetIonLawValue("ION-ADJECTIVE"));
        Loc.AddFunction(fallbackCulture, "ION-SUBJECT", _ => GetIonLawValue("ION-SUBJECT"));
        Loc.AddFunction(fallbackCulture, "ION-WHO", _ => GetIonLawValue("ION-WHO"));
        Loc.AddFunction(fallbackCulture, "ION-MUST", _ => GetIonLawValue("ION-MUST"));
        Loc.AddFunction(fallbackCulture, "ION-THING", _ => GetIonLawValue("ION-THING"));
        Loc.AddFunction(fallbackCulture, "ION-JOB", _ => GetIonLawValue("ION-JOB"));
        Loc.AddFunction(fallbackCulture, "ION-WHO-GENERAL", _ => GetIonLawValue("ION-WHO-GENERAL"));
        Loc.AddFunction(fallbackCulture, "ION-PLURAL", _ => GetIonLawValue("ION-PLURAL"));
        Loc.AddFunction(fallbackCulture, "ION-REQUIRE", _ => GetIonLawValue("ION-REQUIRE"));
        Loc.AddFunction(fallbackCulture, "ION-SEVERITY", _ => GetIonLawValue("ION-SEVERITY"));
        Loc.AddFunction(fallbackCulture, "ION-ALLERGY", _ => GetIonLawValue("ION-ALLERGY"));
        Loc.AddFunction(fallbackCulture, "ION-FEELING", _ => GetIonLawValue("ION-FEELING"));
        Loc.AddFunction(fallbackCulture, "ION-CONCEPT", _ => GetIonLawValue("ION-CONCEPT"));
        Loc.AddFunction(fallbackCulture, "ION-FOOD", _ => GetIonLawValue("ION-FOOD"));
        Loc.AddFunction(fallbackCulture, "ION-DRINK", _ => GetIonLawValue("ION-DRINK"));
        Loc.AddFunction(fallbackCulture, "ION-CHANGE", _ => GetIonLawValue("ION-CHANGE"));
        Loc.AddFunction(fallbackCulture, "ION-WHO-RANDOM", _ => GetIonLawValue("ION-WHO-RANDOM"));
        Loc.AddFunction(fallbackCulture, "ION-AREA", _ => GetIonLawValue("ION-AREA"));
        Loc.AddFunction(fallbackCulture, "ION-PART", _ => GetIonLawValue("ION-PART"));
        Loc.AddFunction(fallbackCulture, "ION-OBJECT", _ => GetIonLawValue("ION-OBJECT"));
        Loc.AddFunction(fallbackCulture, "ION-HARM-PROTECT", _ => GetIonLawValue("ION-HARM-PROTECT"));
        Loc.AddFunction(fallbackCulture, "ION-VERB", _ => GetIonLawValue("ION-VERB"));
    }
}
