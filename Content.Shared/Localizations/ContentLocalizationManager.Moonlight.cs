using System.Globalization;

namespace Content.Shared.Localizations;

public sealed partial class ContentLocalizationManager
{
    private const String Culture = "pt-BR";

    private void InitPortugueseCulture()
    {
        var culture = new CultureInfo(Culture);

        _loc.LoadCulture(culture);

        _loc.AddFunction(culture, "PRESSURE", FormatPressure);
        _loc.AddFunction(culture, "POWERWATTS", FormatPowerWatts);
        _loc.AddFunction(culture, "POWERJOULES", FormatPowerJoules);
        _loc.AddFunction(culture, "ENERGYWATTHOURS", FormatEnergyWattHours);
        _loc.AddFunction(culture, "UNITS", FormatUnits);
        _loc.AddFunction(culture, "TOSTRING", args => FormatToString(culture, args));
        _loc.AddFunction(culture, "LOC", FormatLoc);
        _loc.AddFunction(culture, "NATURALFIXED", FormatNaturalFixed);
        _loc.AddFunction(culture, "NATURALPERCENT", FormatNaturalPercent);
        _loc.AddFunction(culture, "PLAYTIME", FormatPlaytime);

        // TODO: Change this methods to portuguese
        _loc.AddFunction(culture, "MAKEPLURAL", FormatMakePlural);
        _loc.AddFunction(culture, "MANY", FormatMany);
    }


}
