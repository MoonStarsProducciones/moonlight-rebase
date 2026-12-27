// SPDX-License-Identifier: MIT

using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Shared.GameTicking;
using Content.Shared.Hands.Components;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Implants.Components;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Components;
using Content.Shared.Moonlight.Language.Components;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.Shared.Moonlight.Language.Systems;

public sealed partial class LanguageSystem : EntitySystem
{
    public static readonly ProtoId<LanguagePrototype> DefaultLanguage = "TauCetiBasic";
    private static readonly ProtoId<LanguagePrototype>[] DefaultLanguages = [DefaultLanguage];

    public const char ChatPrefixChar = '+';

    [Dependency] private INetManager _net = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    private readonly HashSet<ProtoId<LanguagePrototype>> _scratchSpokenSet = [];
    private readonly HashSet<ProtoId<LanguagePrototype>> _scratchUnderstoodSet = [];
    private readonly List<ProtoId<LanguagePrototype>> _scratchSpokenList = [];
    private readonly List<ProtoId<LanguagePrototype>> _scratchUnderstoodList = [];
    private readonly Dictionary<EntityUid, List<EntityUid>> _grantSources = [];

    /// <summary>
    /// Raised when a speaker's synced language state changes (or when the local server cache updates).
    /// </summary>
    public event Action? OnLanguagesChanged;

    /// <summary>
    /// Current round ID used to keep deterministic obfuscation stable within a round.
    /// </summary>
    public int RoundId => _ticker.RoundId;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LanguageSpeakerComponent, ComponentStartup>(OnSpeakerStartup);
        SubscribeLocalEvent<LanguageSpeakerComponent, MapInitEvent>(OnSpeakerMapInit);
        SubscribeLocalEvent<LanguageSpeakerComponent, AfterAutoHandleStateEvent>(OnSpeakerAfterState);
        SubscribeLocalEvent<LanguageGrantComponent, ComponentStartup>(OnGrantStartup);
        SubscribeLocalEvent<LanguageGrantComponent, MapInitEvent>(OnGrantMapInit);
        SubscribeLocalEvent<LanguageGrantComponent, ComponentRemove>(OnGrantRemove);
        SubscribeLocalEvent<LanguageGrantComponent, EntGotInsertedIntoContainerMessage>(OnGrantInserted);
        SubscribeLocalEvent<LanguageGrantComponent, EntGotRemovedFromContainerMessage>(OnGrantRemoved);
        SubscribeAllEvent<LanguagesSetMessage>(OnLanguagesSetMessage);
    }

    private void OnSpeakerStartup(Entity<LanguageSpeakerComponent> ent, ref ComponentStartup args)
    {
        if (!_net.IsServer)
            return;

        RefreshLanguages(ent.Owner, validateCurrent: true);
    }

    private void OnSpeakerMapInit(Entity<LanguageSpeakerComponent> ent, ref MapInitEvent args)
    {
        if (!_net.IsServer)
            return;

        RefreshLanguages(ent.Owner, validateCurrent: true);
    }

    private void OnSpeakerAfterState(Entity<LanguageSpeakerComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        OnLanguagesChanged?.Invoke();
    }

    private void OnGrantStartup(Entity<LanguageGrantComponent> ent, ref ComponentStartup args)
    {
        InvalidateGrantBeneficiaries(ent.Owner);
    }

    private void OnGrantMapInit(Entity<LanguageGrantComponent> ent, ref MapInitEvent args)
    {
        InvalidateGrantBeneficiaries(ent.Owner);
    }

    private void OnGrantRemove(Entity<LanguageGrantComponent> ent, ref ComponentRemove args)
    {
        if (!_net.IsServer)
            return;

        RemoveGrantBeneficiaries(ent.Owner);
    }

    private void RemoveGrantBeneficiaries(EntityUid grantEntity)
    {
        List<EntityUid>? affected = null;

        foreach (var (holder, sources) in _grantSources)
        {
            if (!sources.Remove(grantEntity))
                continue;

            affected ??= new List<EntityUid>();
            affected.Add(holder);
        }

        if (affected is null)
            return;

        foreach (var holder in affected)
        {
            if (_grantSources.TryGetValue(holder, out var remaining) && remaining.Count == 0)
                _grantSources.Remove(holder);

            RefreshLanguagesCore(holder, validateCurrent: true);
        }
    }

    private void OnGrantInserted(Entity<LanguageGrantComponent> ent, ref EntGotInsertedIntoContainerMessage args)
    {
        if (!_net.IsServer)
            return;

        RefreshGrantHolder(args.Container.Owner);
    }

    private void OnGrantRemoved(Entity<LanguageGrantComponent> ent, ref EntGotRemovedFromContainerMessage args)
    {
        if (!_net.IsServer)
            return;

        RefreshGrantHolder(args.Container.Owner);
    }

    private void InvalidateGrantBeneficiaries(EntityUid grantEntity)
    {
        if (!_net.IsServer)
            return;

        RefreshGrantHolder(grantEntity);

        if (_container.TryGetContainingContainer((grantEntity, null, null), out var container) &&
            container.Owner != grantEntity)
        {
            RefreshGrantHolder(container.Owner);
        }
    }


    private void RefreshGrantHolder(EntityUid holder)
    {
        if (!_net.IsServer || !IsPotentialLanguageHolder(holder))
            return;

        RefreshGrantSources(holder);
        RefreshLanguagesCore(holder, validateCurrent: true);
    }

    private void OnLanguagesSetMessage(LanguagesSetMessage msg, EntitySessionEventArgs args)
    {
        if (!_net.IsServer)
            return;

        if (args.SenderSession.AttachedEntity is not { Valid: true } entity)
            return;

        if (!TryGetLanguage(msg.CurrentLanguage.Id, out var proto))
            return;

        if (!CanSpeak(entity, proto))
            return;

        SetLanguage(entity, msg.CurrentLanguage);
    }

    /// <summary>
    /// Returns the entity's current language prototype, or default when none is set or valid.
    /// </summary>
    public LanguagePrototype GetLanguage(Entity<LanguageSpeakerComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
            return ProtoMan.Index(DefaultLanguage);

        var spoken = GetSpokenLanguages(ent);
        if (ProtoMan.HasIndex(ent.Comp.CurrentLanguage) && spoken.Contains(ent.Comp.CurrentLanguage))
            return ProtoMan.Index<LanguagePrototype>(ent.Comp.CurrentLanguage);

        return ProtoMan.Index(DefaultLanguage);
    }

    /// <summary>
    /// Returns the languages the entity effectively can speak (intrinsic + active grants).
    /// </summary>
    public IReadOnlyList<ProtoId<LanguagePrototype>> GetSpokenLanguages(Entity<LanguageSpeakerComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
        {
            if (!_net.IsServer)
                return DefaultLanguages;

            var detachedSpeaker = TryGetOrCreateSpeaker(ent.Owner);
            if (detachedSpeaker is null)
                return DefaultLanguages;

            RefreshEffectiveLanguages(ent.Owner, detachedSpeaker);
            return detachedSpeaker.EffectiveSpeaks;
        }

        if (!_net.IsServer)
            return ent.Comp.EffectiveSpeaks.Count > 0 ? ent.Comp.EffectiveSpeaks : ent.Comp.Speaks;

        RefreshEffectiveLanguages(ent.Owner, ent.Comp);
        return ent.Comp.EffectiveSpeaks;
    }

    /// <summary>
    /// Returns the languages the entity effectively can understand (intrinsic + active grants).
    /// </summary>
    public IReadOnlyList<ProtoId<LanguagePrototype>> GetUnderstoodLanguages(Entity<LanguageSpeakerComponent?> ent)
    {
        if (!Resolve(ent, ref ent.Comp, false))
        {
            if (!_net.IsServer)
                return DefaultLanguages;

            var detachedSpeaker = TryGetOrCreateSpeaker(ent.Owner);
            if (detachedSpeaker is null)
                return DefaultLanguages;

            RefreshEffectiveLanguages(ent.Owner, detachedSpeaker);
            return detachedSpeaker.EffectiveUnderstands;
        }

        if (!_net.IsServer)
            return ent.Comp.EffectiveUnderstands.Count > 0 ? ent.Comp.EffectiveUnderstands : ent.Comp.Understands;

        RefreshEffectiveLanguages(ent.Owner, ent.Comp);
        return ent.Comp.EffectiveUnderstands;
    }

    /// <summary>
    /// Whether the entity is able to speak the given language.
    /// </summary>
    public bool CanSpeak(Entity<LanguageSpeakerComponent?> ent, ProtoId<LanguagePrototype> language)
    {
        if (!ProtoMan.HasIndex(language))
            return false;

        return GetSpokenLanguages(ent).Contains(language);
    }

    /// <summary>
    /// Whether the listener can understand the given language.
    /// </summary>
    public bool CanUnderstand(EntityUid listener, ProtoId<LanguagePrototype> language)
    {
        if (!ProtoMan.HasIndex(language))
            return false;

        if (TryComp<UniversalLanguageSpeakerComponent>(listener, out var universal) && universal.Enabled)
            return true;

        return GetUnderstoodLanguages(listener).Contains(language);
    }

    /// <summary>
    /// Whether the listener can understand the given language prototype ID.
    /// </summary>
    public bool CanUnderstand(EntityUid listener, string? languageId)
    {
        if (string.IsNullOrEmpty(languageId))
            return true;

        return TryGetLanguage(languageId, out var language) && CanUnderstand(listener, language);
    }

    /// <summary>
    /// Changes the entity's current language if it is able to speak it.
    /// </summary>
    public bool SetLanguage(Entity<LanguageSpeakerComponent?> ent, ProtoId<LanguagePrototype> language)
    {
        if (!CanSpeak(ent, language))
            return false;

        if (!TryComp<LanguageSpeakerComponent>(ent, out var speaker))
            return language == DefaultLanguage;

        if (speaker.CurrentLanguage == language)
            return true;

        speaker.CurrentLanguage = language;
        DirtyField(ent.Owner, speaker, nameof(LanguageSpeakerComponent.CurrentLanguage));
        return true;
    }

    /// <summary>
    /// Resolves a language prototype ID, with a case-insensitive fallback.
    /// </summary>
    public bool TryGetLanguage(string? id, [NotNullWhen(true)] out LanguagePrototype? language)
    {
        if (string.IsNullOrEmpty(id))
        {
            language = null;
            return false;
        }

        if (ProtoMan.TryIndex(id, out language))
            return true;

        foreach (var proto in ProtoMan.EnumeratePrototypes<LanguagePrototype>())
        {
            if (!proto.ID.Equals(id, StringComparison.OrdinalIgnoreCase))
                continue;

            language = proto;
            return true;
        }

        language = null;
        return false;
    }

    /// <summary>
    /// Attempts to resolve a language from a leading <see cref="ChatPrefixChar"/> prefix (for example <c>+mar</c>).
    /// Falls back to the entity's current language.
    /// </summary>
    public LanguagePrototype GetLanguageFromPrefix(
        Entity<LanguageSpeakerComponent?> ent,
        ref string input,
        out bool parsed,
        bool modifyText = false)
    {
        parsed = false;
        var fallback = GetLanguage(ent);

        if (string.IsNullOrEmpty(input) || input[0] != ChatPrefixChar)
            return fallback;

        var text = input[1..];
        if (text.Length == 0)
            return fallback;

        LanguagePrototype? match = null;
        var matchLength = 0;

        foreach (var langId in GetSpokenLanguages(ent))
        {
            if (!ProtoMan.TryIndex(langId, out LanguagePrototype? lang) || string.IsNullOrEmpty(lang.ChatPrefix))
                continue;

            var chatPrefix = lang.ChatPrefix;
            if (chatPrefix.Length <= matchLength ||
                !text.StartsWith(chatPrefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            match = lang;
            matchLength = chatPrefix.Length;
        }

        if (match is null)
            return fallback;

        if (modifyText)
            input = text[matchLength..];

        parsed = true;
        return match;
    }

    /// <summary>
    /// Asks the server to switch the local player's current language.
    /// </summary>
    public void RequestSetLanguage(ProtoId<LanguagePrototype> language)
    {
        if (!_net.IsClient)
            return;

        RaiseNetworkEvent(new LanguagesSetMessage(language));
    }

    /// <summary>
    /// Recomputes and syncs the effective language lists for a speaker after grants or state change.
    /// </summary>
    public void RefreshLanguages(EntityUid uid, bool validateCurrent = true)
    {
        if (!_net.IsServer || !IsPotentialLanguageHolder(uid))
            return;

        RefreshGrantSources(uid);
        RefreshLanguagesCore(uid, validateCurrent);
    }

    private void RefreshLanguagesCore(EntityUid uid, bool validateCurrent)
    {
        if (!_net.IsServer)
            return;

        var speaker = TryGetOrCreateSpeaker(uid);
        if (speaker is null)
            return;

        RefreshEffectiveLanguages(uid, speaker);

        if (validateCurrent && (string.IsNullOrEmpty(speaker.CurrentLanguage.Id) ||
                                !speaker.EffectiveSpeaks.Contains(speaker.CurrentLanguage)))
        {
            if (speaker.CurrentLanguage == DefaultLanguage)
                return;

            speaker.CurrentLanguage = DefaultLanguage;
            DirtyField(uid, speaker, nameof(LanguageSpeakerComponent.CurrentLanguage));
        }
    }

    private LanguageSpeakerComponent? TryGetOrCreateSpeaker(EntityUid uid)
    {
        if (TryComp<LanguageSpeakerComponent>(uid, out var speaker))
            return speaker;

        if (!HasEnabledGrantSource(uid) || !IsPotentialLanguageHolder(uid))
            return null;

        speaker = EnsureComp<LanguageSpeakerComponent>(uid);
        if (!speaker.Speaks.Contains(DefaultLanguage))
            speaker.Speaks.Add(DefaultLanguage);
        if (!speaker.Understands.Contains(DefaultLanguage))
            speaker.Understands.Add(DefaultLanguage);

        Dirty(uid, speaker);
        return speaker;
    }

    private bool HasEnabledGrantSource(EntityUid uid)
    {
        if (!_grantSources.TryGetValue(uid, out var sources))
            return false;

        foreach (var source in sources)
        {
            if (TryComp<LanguageGrantComponent>(source, out var grant) && grant.Enabled)
                return true;
        }

        return false;
    }

    private bool IsPotentialLanguageHolder(EntityUid uid)
    {
        return HasComp<LanguageSpeakerComponent>(uid) ||
               HasComp<HandsComponent>(uid) ||
               HasComp<InventoryComponent>(uid) ||
               HasComp<ImplantedComponent>(uid) ||
               HasComp<MobStateComponent>(uid);
    }

    private void RefreshGrantSources(EntityUid holder)
    {
        if (!_net.IsServer)
            return;

        if (!IsPotentialLanguageHolder(holder))
        {
            _grantSources.Remove(holder);
            return;
        }

        List<EntityUid>? sources = null;
        AddGrantSource(holder, ref sources);

        if (TryComp<InventoryComponent>(holder, out var inventory))
        {
            foreach (var slot in inventory.Containers)
            {
                if (slot.ContainedEntity is { } item)
                    AddGrantSource(item, ref sources);
            }
        }

        if (TryComp<HandsComponent>(holder, out var hands))
        {
            foreach (var held in _hands.EnumerateHeld((holder, hands)))
                AddGrantSource(held, ref sources);
        }

        if (TryComp<ImplantedComponent>(holder, out var implanted) && implanted.ImplantContainer is { } implantContainer)
        {
            foreach (var implant in implantContainer.ContainedEntities)
                AddGrantSource(implant, ref sources);
        }

        if (sources is null)
            _grantSources.Remove(holder);
        else
            _grantSources[holder] = sources;
    }

    private void AddGrantSource(EntityUid source, ref List<EntityUid>? sources)
    {
        if (!HasComp<LanguageGrantComponent>(source))
            return;

        sources ??= new List<EntityUid>();
        if (!sources.Contains(source))
            sources.Add(source);
    }

    private void RefreshEffectiveLanguages(EntityUid uid, LanguageSpeakerComponent speaker)
    {
        if (!_net.IsServer)
            return;

        _scratchSpokenSet.Clear();
        _scratchUnderstoodSet.Clear();
        _scratchSpokenList.Clear();
        _scratchUnderstoodList.Clear();

        foreach (var language in speaker.Speaks)
            AddSpokenLanguage(language);

        foreach (var language in speaker.Understands)
            AddUnderstoodLanguage(language);

        if (_grantSources.TryGetValue(uid, out var sources))
        {
            foreach (var source in sources)
            {
                if (!TryComp<LanguageGrantComponent>(source, out var grant) || !grant.Enabled)
                    continue;

                foreach (var language in grant.Speaks)
                {
                    AddSpokenLanguage(language);
                    AddUnderstoodLanguage(language);
                }

                foreach (var language in grant.Understands)
                    AddUnderstoodLanguage(language);
            }
        }

        if (!ListsEqual(_scratchSpokenList, speaker.EffectiveSpeaks))
        {
            speaker.EffectiveSpeaks = new List<ProtoId<LanguagePrototype>>(_scratchSpokenList);
            DirtyField(uid, speaker, nameof(LanguageSpeakerComponent.EffectiveSpeaks));
        }

        if (!ListsEqual(_scratchUnderstoodList, speaker.EffectiveUnderstands))
        {
            speaker.EffectiveUnderstands = new List<ProtoId<LanguagePrototype>>(_scratchUnderstoodList);
            DirtyField(uid, speaker, nameof(LanguageSpeakerComponent.EffectiveUnderstands));
        }
    }

    private static bool ListsEqual(
        List<ProtoId<LanguagePrototype>> first,
        List<ProtoId<LanguagePrototype>> second)
    {
        if (first.Count != second.Count)
            return false;

        for (var i = 0; i < first.Count; i++)
        {
            if (first[i] != second[i])
                return false;
        }

        return true;
    }

    private void AddSpokenLanguage(ProtoId<LanguagePrototype> language)
    {
        if (string.IsNullOrEmpty(language.Id) || !ProtoMan.HasIndex(language) || !_scratchSpokenSet.Add(language))
            return;

        _scratchSpokenList.Add(language);
    }

    private void AddUnderstoodLanguage(ProtoId<LanguagePrototype> language)
    {
        if (string.IsNullOrEmpty(language.Id) || !ProtoMan.HasIndex(language) || !_scratchUnderstoodSet.Add(language))
            return;

        _scratchUnderstoodList.Add(language);
    }

    /// <summary>
    /// Obfuscates a message according to the language's obfuscation method.
    /// </summary>
    public string ObfuscateSpeech(string message, LanguagePrototype language)
    {
        return language.Obfuscation.Obfuscate(message, this);
    }

    /// <summary>
    /// Obfuscates a message according to the language's obfuscation method.
    /// </summary>
    public string ObfuscateSpeech(string message, ProtoId<LanguagePrototype> language)
    {
        return ProtoMan.TryIndex(language, out LanguagePrototype? proto)
            ? ObfuscateSpeech(message, proto)
            : message;
    }
}
