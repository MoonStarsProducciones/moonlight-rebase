// SPDX-License-Identifier: MIT

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using Content.Shared.CCVar;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Network;

namespace Content.Shared.Localizations;

public sealed partial class ContentLocalizationManager
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private ILogManager _logManager = default!;
    [Dependency] private INetManager _net = default!;

    public static readonly IReadOnlyList<string> SupportedCultures = ["en-US", "pt-BR"];

    public event Action? CultureChanged;

    private bool _cultureEventsSubscribed;
    private bool _clientConnected;

    public bool HasActiveEnforcedCulture()
    {
        return TryGetActiveEnforcedCulture(out _);
    }

    public bool TryGetActiveEnforcedCulture([NotNullWhen(true)] out string? culture)
    {
        culture = null;
        if (!ShouldUseEnforcedCulture())
            return false;

        if (!TryResolveSupportedCulture(_cfg.GetCVar(CCVars.EnforcedCulture), out var resolved))
            return false;

        culture = resolved.Name;
        return true;
    }

    private void InitializeMoonlightLocalization()
    {
        if (_net.IsClient)
        {
            _clientConnected = _net.IsConnected;
            if (!_clientConnected && !string.IsNullOrEmpty(_cfg.GetCVar(CCVars.EnforcedCulture)))
                _cfg.SetCVar(CCVars.EnforcedCulture, string.Empty, force: true);
        }

        ApplyCulture();

        if (_cultureEventsSubscribed)
            return;

        _cultureEventsSubscribed = true;
        _cfg.OnValueChanged(CCVars.EnforcedCulture, _ => ApplyCulture());
        _cfg.OnValueChanged(CVars.LocCultureName, OnPreferredCultureChanged);

        if (_net.IsClient)
        {
            _net.Connected += OnClientConnected;
            _net.Disconnect += OnClientDisconnected;
        }
    }

    private void OnPreferredCultureChanged(string _)
    {
        if (_net.IsClient)
            return;

        ApplyCulture();
    }

    private void OnClientConnected(object? sender, NetChannelArgs args)
    {
        _clientConnected = true;
        ApplyCulture();
    }

    private void OnClientDisconnected(object? sender, NetDisconnectedArgs args)
    {
        _clientConnected = false;
        if (!string.IsNullOrEmpty(_cfg.GetCVar(CCVars.EnforcedCulture)))
            _cfg.SetCVar(CCVars.EnforcedCulture, string.Empty, force: true);
        ApplyCulture();
    }

    private void ApplyCulture()
    {
        var previous = _loc.DefaultCulture;
        var fallback = new CultureInfo(FallbackCultureName);
        if (!_loc.HasCulture(fallback))
            _loc.LoadCulture(fallback);
        RegisterFunctions(fallback);

        var active = ResolveActiveCulture();
        if (active.Name != fallback.Name)
        {
            if (!_loc.HasCulture(active))
                _loc.LoadCulture(active);
            RegisterFunctions(active);
        }

        _loc.SetCulture(active);
        _loc.SetFallbackCulture(fallback);

        if (previous == null || !string.Equals(previous.Name, active.Name, StringComparison.OrdinalIgnoreCase))
            CultureChanged?.Invoke();
    }

    private CultureInfo GetActiveCulture()
    {
        return _loc.DefaultCulture ?? CultureInfo.GetCultureInfo(FallbackCultureName);
    }

    private static string FormatListInternal(List<string> list, string conjunctionKey)
    {
        if (list.Count <= 0)
            return string.Empty;
        if (list.Count == 1)
            return list[0];

        var conjunction = Loc.GetString(conjunctionKey);
        if (list.Count == 2)
            return $"{list[0]} {conjunction} {list[1]}";

        var separator = Loc.GetString("generic-list-separator");
        var conjunctionPrefix = Loc.GetString("generic-list-conjunction-prefix");
        return $"{string.Join(separator, list.GetRange(0, list.Count - 1))}{conjunctionPrefix}{conjunction} {list[^1]}";
    }

    private bool ShouldUseEnforcedCulture()
    {
        return !_net.IsClient || _clientConnected;
    }

    private CultureInfo ResolveActiveCulture()
    {
        var enforced = ShouldUseEnforcedCulture()
            ? _cfg.GetCVar(CCVars.EnforcedCulture)
            : string.Empty;

        if (!string.IsNullOrWhiteSpace(enforced))
        {
            if (TryResolveSupportedCulture(enforced, out var forced))
                return forced;

            _logManager.GetSawmill("localization").Warning(
                $"Unknown loc.enforced_culture '{enforced}', falling back to loc.culture_name.");
        }

        var requested = _cfg.GetCVar(CVars.LocCultureName);
        if (TryResolveSupportedCulture(requested, out var preferred))
            return preferred;

        return new CultureInfo(FallbackCultureName);
    }

    private static bool TryResolveSupportedCulture(string? name, [NotNullWhen(true)] out CultureInfo? culture)
    {
        var match = SupportedCultures.FirstOrDefault(
            c => c.Equals(name, StringComparison.OrdinalIgnoreCase));

        if (match == null)
        {
            culture = null;
            return false;
        }

        culture = CultureInfo.GetCultureInfo(match);
        return true;
    }

    private void RegisterFunctions(CultureInfo culture)
    {
        _loc.AddFunction(culture, "PRESSURE", FormatPressure);
        _loc.AddFunction(culture, "POWERWATTS", FormatPowerWatts);
        _loc.AddFunction(culture, "POWERJOULES", FormatPowerJoules);
        // NOTE: ENERGYWATTHOURS() still takes a value in joules, but formats as watt-hours.
        _loc.AddFunction(culture, "ENERGYWATTHOURS", FormatEnergyWattHours);
        _loc.AddFunction(culture, "UNITS", FormatUnits);
        _loc.AddFunction(culture, "TOSTRING", args => FormatToString(culture, args));
        _loc.AddFunction(culture, "LOC", FormatLoc);
        _loc.AddFunction(culture, "NATURALFIXED", FormatNaturalFixed);
        _loc.AddFunction(culture, "NATURALPERCENT", FormatNaturalPercent);
        _loc.AddFunction(culture, "PLAYTIME", FormatPlaytime);

        // Moonlight - English plural helpers
        if (culture.Name == FallbackCultureName)
        {
            _loc.AddFunction(culture, "MAKEPLURAL", FormatMakePlural);
            _loc.AddFunction(culture, "MANY", FormatMany);
        }
    }
}
