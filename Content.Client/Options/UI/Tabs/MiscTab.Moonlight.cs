// SPDX-License-Identifier: MIT

using System.Globalization;
using Content.Client.Options.UI;
using Content.Shared.CCVar;
using Content.Shared.Localizations;
using Robust.Client.UserInterface.Controls;
using Robust.Shared;
using Robust.Shared.Configuration;
using Robust.Shared.Localization;
using Robust.Shared.Network;

namespace Content.Client.Options.UI.Tabs;

public sealed partial class MiscTab
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private ILocalizationManager _loc = default!;
    [Dependency] private ContentLocalizationManager _contentLoc = default!;
    [Dependency] private INetManager _net = default!;

    private ControlledLanguageOption? _languageOption;

    private void InitializeMoonlightLanguageOptions()
    {
        var languageEntries = new List<OptionDropDownCVar<string>.ValueOption>();
        foreach (var code in ContentLocalizationManager.SupportedCultures)
        {
            languageEntries.Add(new OptionDropDownCVar<string>.ValueOption(
                code,
                GetLanguageDisplayName(code)));
        }

        _languageOption = Control.AddOption(new ControlledLanguageOption(
            Control,
            _cfg,
            _contentLoc,
            DropDownLanguage,
            languageEntries));

        UpdateMoonlightLanguageUi();
        _cfg.OnValueChanged(CCVars.EnforcedCulture, _ => UpdateMoonlightLanguageUi());
        _cfg.OnValueChanged(CVars.LocCultureName, _ => UpdateMoonlightLanguageUi());
        _net.Connected += (_, _) => UpdateMoonlightLanguageUi();
        _net.Disconnect += (_, _) => UpdateMoonlightLanguageUi();
    }

    private void UpdateMoonlightLanguageUi()
    {
        var enforced = _contentLoc.HasActiveEnforcedCulture();

        _languageOption?.LoadValue();
        DropDownLanguage.Button.Disabled = enforced;
        LanguageRestartNote.Visible = !enforced;
        LanguageEnforcedNote.Visible = enforced;
        LanguageEnforcedNote.Text = Loc.GetString("ui-options-language-enforced");

        Control.ValueChanged();
    }

    private string GetLanguageDisplayName(string code)
    {
        var key = $"ui-options-language-{code.ToLowerInvariant()}";
        return _loc.TryGetString(key, out var name)
            ? name
            : CultureInfo.GetCultureInfo(code).NativeName;
    }

    // Moonlight - Controlled by us.
    private sealed class ControlledLanguageOption : BaseOption
    {
        private readonly IConfigurationManager _cfg;
        private readonly ContentLocalizationManager _contentLoc;
        private readonly OptionDropDown _dropDown;
        private readonly IReadOnlyList<OptionDropDownCVar<string>.ValueOption> _entries;

        public ControlledLanguageOption(
            OptionsTabControlRow controller,
            IConfigurationManager cfg,
            ContentLocalizationManager contentLoc,
            OptionDropDown dropDown,
            IReadOnlyList<OptionDropDownCVar<string>.ValueOption> entries)
            : base(controller)
        {
            _cfg = cfg;
            _contentLoc = contentLoc;
            _dropDown = dropDown;
            _entries = entries;

            var button = dropDown.Button;
            for (var i = 0; i < entries.Count; i++)
            {
                button.AddItem(entries[i].Label, i);
                button.SetItemMetadata(i, entries[i].Key);
            }

            button.OnItemSelected += args =>
            {
                button.SelectId(args.Id);
                ValueChanged();
            };
        }

        private string? SelectedCulture
        {
            get => _dropDown.Button.SelectedMetadata as string;
        }

        public override void LoadValue()
        {
            var enforced = _contentLoc.TryGetActiveEnforcedCulture(out var enforcedCulture);
            var value = enforced ? enforcedCulture! : _cfg.GetCVar(CVars.LocCultureName);
            LoadCultureSelection(value);
        }

        public override void SaveValue()
        {
            if (_contentLoc.HasActiveEnforcedCulture())
                return;

            if (SelectedCulture is not { } culture)
                return;

            _cfg.SetCVar(CVars.LocCultureName, culture);
        }

        public override void ResetToDefault()
        {
            if (_contentLoc.HasActiveEnforcedCulture())
                return;

            LoadCultureSelection(CVars.LocCultureName.DefaultValue);
        }

        public override bool IsModified()
        {
            if (_contentLoc.HasActiveEnforcedCulture())
                return false;

            return !string.Equals(SelectedCulture, _cfg.GetCVar(CVars.LocCultureName), StringComparison.OrdinalIgnoreCase);
        }

        public override bool IsModifiedFromDefault()
        {
            if (_contentLoc.HasActiveEnforcedCulture())
                return false;

            return !string.Equals(SelectedCulture, CVars.LocCultureName.DefaultValue, StringComparison.OrdinalIgnoreCase);
        }

        private void LoadCultureSelection(string culture)
        {
            for (var i = 0; i < _entries.Count; i++)
            {
                if (!string.Equals(_entries[i].Key, culture, StringComparison.OrdinalIgnoreCase))
                    continue;

                _dropDown.Button.SelectId(i);
                break;
            }
        }
    }
}
