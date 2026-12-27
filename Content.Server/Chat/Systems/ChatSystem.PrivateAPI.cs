using System.Linq;
using Content.Shared.Administration;
using Content.Shared.Bed.Sleep;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.IdentityManagement;
using Content.Shared.Moonlight.Language;
using Content.Shared.Moonlight.Language.Systems;
using Content.Shared.Radio;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Utility;

namespace Content.Server.Chat.Systems;

public sealed partial class ChatSystem
{
    [Dependency] private LanguageSystem _language = default!;

    private void SendEntitySpeak(
        EntityUid source,
        string originalMessage,
        ChatTransmitRange range,
        string? nameOverride,
        bool hideLog = false,
        bool ignoreActionBlocker = false,
        LanguagePrototype? languageOverride = null
        )
    {
        var language = languageOverride ?? _language.GetLanguage(source);
        if (!CanSpeakInLanguage(source, language, ignoreActionBlocker))
            return;

        var message = language.SpeechOverride.RequireSpeech
            ? TransformSpeech(source, originalMessage)
            : originalMessage;

        if (message.Length == 0)
            return;

        var speech = GetSpeechVerb(source, message);

        // get the entity's apparent name (if no override provided).
        string name;
        if (nameOverride != null)
        {
            name = nameOverride;
        }
        else
        {
            var nameEv = new TransformSpeakerNameEvent(source, Name(source));
            RaiseLocalEvent(source, nameEv);
            name = nameEv.VoiceName;
            // Check for a speech verb override
            if (nameEv.SpeechVerb != null && ProtoMan.Resolve(nameEv.SpeechVerb, out var proto))
                speech = proto;
        }

        var messageName = ChatNameLinks ? $"[textlink=\"{FormattedMessage.EscapeStringParameter(name)}\" entity=\"{GetNetEntity(source)}\" entitynamecolor=\"true\"]" : FormattedMessage.EscapeText(name);

        var verb = LanguagePresentation.ResolveVerb(language, speech, _random);
        var fontId = LanguagePresentation.ResolveFontId(language, speech);
        var fontSize = LanguagePresentation.ResolveFontSize(language, speech);
        var color = language.SpeechOverride.Color;

        var wrappedMessage = BuildEntitySayWrappedMessage(language, speech.Bold, messageName, verb, fontId, fontSize, color, message);
        string? languageObfuscatedMessage = null;

        if (LanguagePresentation.IsDefaultFastPath(language))
        {
            SendInVoiceRange(ChatChannel.Local, message, wrappedMessage, source, range);
        }
        else
        {
            languageObfuscatedMessage = _language.ObfuscateSpeech(message, language);
            var wrappedObfuscatedMessage = BuildEntitySayWrappedMessage(language, speech.Bold, messageName, verb, fontId, fontSize, color, languageObfuscatedMessage);
            SendInVoiceRange(ChatChannel.Local, message, wrappedMessage, languageObfuscatedMessage, wrappedObfuscatedMessage, language, source, range);
        }

        var ev = new EntitySpokeEvent(source, message, null, null, language.ID, languageObfuscatedMessage);
        RaiseLocalEvent(source, ev, true);

        // To avoid logging any messages sent by entities that are not players, like vendors, cloning, etc.
        // Also doesn't log if hideLog is true.
        if (!HasComp<ActorComponent>(source) || hideLog)
            return;

        if (originalMessage == message)
        {
            if (name != Name(source))
                _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Say from {source} as {name}: {originalMessage}.");
            else
                _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Say from {source}: {originalMessage}.");
        }
        else
        {
            if (name != Name(source))
                _adminLogger.Add(LogType.Chat, LogImpact.Low,
                    $"Say from {source} as {name}, original: {originalMessage}, transformed: {message}.");
            else
                _adminLogger.Add(LogType.Chat, LogImpact.Low,
                    $"Say from {source}, original: {originalMessage}, transformed: {message}.");
        }
    }

    private void SendEntityWhisper(
        EntityUid source,
        string originalMessage,
        ChatTransmitRange range,
        RadioChannelPrototype? channel,
        string? nameOverride,
        bool hideLog = false,
        bool ignoreActionBlocker = false,
        LanguagePrototype? languageOverride = null
        )
    {
        var language = languageOverride ?? _language.GetLanguage(source);
        if (!CanSpeakInLanguage(source, language, ignoreActionBlocker))
            return;

        var cleanMessage = FormattedMessage.RemoveMarkupOrThrow(originalMessage);
        var message = language.SpeechOverride.RequireSpeech
            ? TransformSpeech(source, cleanMessage)
            : cleanMessage;
        if (message.Length == 0)
            return;

        // get the entity's name by visual identity (if no override provided).
        string identityName = FormattedMessage.EscapeText(nameOverride ?? Identity.Name(source, EntityManager));
        // get the entity's name by voice (if no override provided).
        string voiceName;
        if (nameOverride != null)
        {
            voiceName = nameOverride;
        }
        else
        {
            var nameEv = new TransformSpeakerNameEvent(source, Name(source));
            RaiseLocalEvent(source, nameEv);
            voiceName = nameEv.VoiceName;
        }
        voiceName = FormattedMessage.EscapeText(voiceName);

        var speech = GetSpeechVerb(source, message);
        var verb = LanguagePresentation.ResolveVerb(language, speech, _random);
        var fontId = LanguagePresentation.ResolveFontId(language, speech);
        var fontSize = LanguagePresentation.ResolveFontSize(language, speech);
        var color = language.SpeechOverride.Color;

        var readabilityObfuscated = ObfuscateMessageReadability(message, 0.2f);
        var isDefaultFastPath = LanguagePresentation.IsDefaultFastPath(language);
        string? languageObfuscatedMessage = null;

        var wrappedReadable = BuildEntityWhisperWrappedMessage(language, false, voiceName, verb, fontId, fontSize, color, message);
        var wrappedReadableMuffled = BuildEntityWhisperWrappedMessage(language, false, identityName, verb, fontId, fontSize, color, readabilityObfuscated);
        var wrappedReadableUnknown = BuildEntityWhisperWrappedMessage(language, true, null, verb, fontId, fontSize, color, readabilityObfuscated);

        string? wrappedObfuscatedReadable = null;
        string? wrappedObfuscatedMuffled = null;
        string? wrappedObfuscatedUnknown = null;

        if (!isDefaultFastPath)
        {
            languageObfuscatedMessage = _language.ObfuscateSpeech(message, language);
            wrappedObfuscatedReadable = BuildEntityWhisperWrappedMessage(language, false, voiceName, verb, fontId, fontSize, color, languageObfuscatedMessage);
            wrappedObfuscatedMuffled = BuildEntityWhisperWrappedMessage(language, false, identityName, verb, fontId, fontSize, color, languageObfuscatedMessage);
            wrappedObfuscatedUnknown = BuildEntityWhisperWrappedMessage(language, true, null, verb, fontId, fontSize, color, languageObfuscatedMessage);
        }

        foreach (var (session, data) in GetRecipients(source, WhisperMuffledRange))
        {
            if (session.AttachedEntity is not { Valid: true } playerEntity)
                continue;

            if (MessageRangeCheck(session, data, range) != MessageRangeCheckResult.Full)
                continue;

            var listener = playerEntity;
            var understands = isDefaultFastPath || _language.CanUnderstand(listener, language);

            if (data.Range <= WhisperClearRange || data.Observer)
            {
                _chatManager.ChatMessageToOne(ChatChannel.Whisper,
                    understands ? message : languageObfuscatedMessage!,
                    understands ? wrappedReadable : wrappedObfuscatedReadable!,
                    source, false, session.Channel);
            }
            else if (_examineSystem.InRangeUnOccluded(source, listener, WhisperMuffledRange))
            {
                _chatManager.ChatMessageToOne(ChatChannel.Whisper,
                    understands ? readabilityObfuscated : languageObfuscatedMessage!,
                    understands ? wrappedReadableMuffled : wrappedObfuscatedMuffled!,
                    source, false, session.Channel);
            }
            else
            {
                _chatManager.ChatMessageToOne(ChatChannel.Whisper,
                    understands ? readabilityObfuscated : languageObfuscatedMessage!,
                    understands ? wrappedReadableUnknown : wrappedObfuscatedUnknown!,
                    source, false, session.Channel);
            }
        }

        _replay.RecordServerMessage(new ChatMessage(ChatChannel.Whisper, message, wrappedReadable, GetNetEntity(source), null, MessageRangeHideChatForReplay(range)));

        var spokeEv = new EntitySpokeEvent(source, message, channel, readabilityObfuscated, language.ID, languageObfuscatedMessage);
        RaiseLocalEvent(source, spokeEv, true);
        if (!hideLog)
            if (originalMessage == message)
            {
                if (voiceName != Name(source))
                    _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Whisper from {source} as {voiceName}: {originalMessage}.");
                else
                    _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Whisper from {source}: {originalMessage}.");
            }
            else
            {
                if (voiceName != Name(source))
                    _adminLogger.Add(LogType.Chat, LogImpact.Low,
                    $"Whisper from {source} as {voiceName}, original: {originalMessage}, transformed: {message}.");
                else
                    _adminLogger.Add(LogType.Chat, LogImpact.Low,
                    $"Whisper from {source}, original: {originalMessage}, transformed: {message}.");
            }
    }

    private bool CanSpeakInLanguage(EntityUid source, LanguagePrototype language, bool ignoreActionBlocker)
    {
        if (ignoreActionBlocker)
            return true;

        if (language.SpeechOverride.RequireSpeech)
            return _actionBlocker.CanSpeak(source);

        // Non-verbal languages bypass speech/mute status effects, but not admin mute, sleep, or incapacitation.
        if (TryComp<AdminFrozenComponent>(source, out var frozen) && frozen.Muted)
            return false;

        if (HasComp<SleepingComponent>(source))
            return false;

        return !_mobStateSystem.IsDead(source) && !_mobStateSystem.IsCritical(source);
    }

    private string BuildEntitySayWrappedMessage(
        LanguagePrototype language,
        bool bold,
        string entityName,
        string verb,
        string fontId,
        int fontSize,
        Color? color,
        string message)
    {
        var escapedMessage = FormattedMessage.EscapeText(message);
        var displayName = LanguagePresentation.AppendVisibleLanguageTag(entityName, language);
        string wrapId;

        if (language.SpeechOverride.MessageWrapOverrides.TryGetValue(InGameICChatType.Speak, out var wrapOverride))
            wrapId = wrapOverride.ToString();
        else if (color is not null)
            wrapId = bold
                ? "chat-manager-entity-say-bold-language-wrap-message"
                : "chat-manager-entity-say-language-wrap-message";
        else
            wrapId = bold
                ? "chat-manager-entity-say-bold-wrap-message"
                : "chat-manager-entity-say-wrap-message";

        return Loc.GetString(wrapId,
            ("entityName", displayName),
            ("verb", verb),
            ("fontType", fontId),
            ("fontSize", fontSize),
            ("color", (color ?? Color.LightGray).ToHex()),
            ("message", escapedMessage));
    }

    private string BuildEntityWhisperWrappedMessage(
        LanguagePrototype language,
        bool unknown,
        string? entityName,
        string verb,
        string fontId,
        int fontSize,
        Color? color,
        string message)
    {
        var escapedMessage = FormattedMessage.EscapeText(message);
        var displayName = unknown ? string.Empty : LanguagePresentation.AppendVisibleLanguageTag(entityName ?? string.Empty, language);

        if (!unknown && language.SpeechOverride.MessageWrapOverrides.TryGetValue(InGameICChatType.Whisper, out var wrapOverride))
        {
            return Loc.GetString(wrapOverride.ToString(),
                ("entityName", displayName),
                ("verb", verb),
                ("fontType", fontId),
                ("fontSize", fontSize),
                ("color", (color ?? Color.LightGray).ToHex()),
                ("message", escapedMessage));
        }

        if (color is { } messageColor)
        {
            if (unknown)
            {
                return Loc.GetString("chat-manager-entity-whisper-unknown-language-wrap-message",
                    ("fontType", fontId),
                    ("fontSize", fontSize),
                    ("color", messageColor.ToHex()),
                    ("message", escapedMessage));
            }

            return Loc.GetString("chat-manager-entity-whisper-language-wrap-message",
                ("entityName", displayName),
                ("fontType", fontId),
                ("fontSize", fontSize),
                ("color", messageColor.ToHex()),
                ("message", escapedMessage));
        }

        if (unknown)
        {
            return Loc.GetString("chat-manager-entity-whisper-unknown-wrap-message",
                ("message", escapedMessage));
        }

        return Loc.GetString("chat-manager-entity-whisper-wrap-message",
            ("entityName", displayName),
            ("message", escapedMessage));
    }

    protected override void SendEntityEmote(
        EntityUid source,
        string action,
        ChatTransmitRange range,
        string? nameOverride,
        bool hideLog = false,
        bool checkEmote = true,
        bool ignoreActionBlocker = false,
        NetUserId? author = null
        )
    {
        if (!_actionBlocker.CanEmote(source) && !ignoreActionBlocker)
            return;

        // get the entity's apparent name (if no override provided).
        var ent = Identity.Entity(source, EntityManager);
        string name = FormattedMessage.EscapeText(nameOverride ?? Name(ent));
        var message = FormattedMessage.EscapeText(action);

        // Emotes use Identity.Name, since it doesn't actually involve your voice at all.
        var wrappedMessage = Loc.GetString("chat-manager-entity-me-wrap-message",
            ("entityName", name),
            ("entity", ent),
            ("message", FormattedMessage.RemoveMarkupOrThrow(message)));

        if (checkEmote &&
            !TryEmoteChatInput(source, action))
            return;

        SendInVoiceRange(ChatChannel.Emotes, action, wrappedMessage, source, range, author);
        if (!hideLog)
            if (name != Name(source))
                _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Emote from {source} as {name}: {action}");
            else
                _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Emote from {source}: {action}");
    }

    // ReSharper disable once InconsistentNaming
    private void SendLOOC(EntityUid source, ICommonSession player, string message, bool hideChat)
    {
        var name = FormattedMessage.EscapeText(Identity.Name(source, EntityManager));
        name = ChatNameLinks ? $"[textlink=\"{FormattedMessage.EscapeStringParameter(name)}\" entity=\"{GetNetEntity(source)}\" color=\"{ChatChannel.LOOC.TextColor().ToHex()}\"]": FormattedMessage.EscapeText(name);
        if (_adminManager.IsAdmin(player))
        {
            if (!_adminLoocEnabled) return;
        }
        else if (!_loocEnabled) return;

        // If crit player LOOC is disabled, don't send the message at all.
        if (!_critLoocEnabled && _mobStateSystem.IsCritical(source))
            return;

        var wrappedMessage = Loc.GetString("chat-manager-entity-looc-wrap-message",
            ("entityName", name),
            ("message", FormattedMessage.EscapeText(message)));

        SendInVoiceRange(ChatChannel.LOOC, message, wrappedMessage, source, hideChat ? ChatTransmitRange.HideChat : ChatTransmitRange.Normal, player.UserId);
        _adminLogger.Add(LogType.Chat, LogImpact.Low, $"LOOC from {source}: {message}");
    }

    private void SendDeadChat(EntityUid source, ICommonSession player, string message, bool hideChat)
    {
        if (!_adminManager.IsAdmin(player) && !_deadChatEnabled)
            return;

        var clients = GetDeadChatClients();
        string wrappedMessage;
        if (_adminManager.IsAdmin(player))
        {
            var userName = ChatNameLinks ? $"[textlink=\"{FormattedMessage.EscapeStringParameter(player.Channel.UserName)}\" entity=\"{GetNetEntity(source)}\" color=\"{ChatChannel.Dead.TextColor().ToHex()}\"]" : FormattedMessage.EscapeText(player.Channel.UserName);
            wrappedMessage = Loc.GetString("chat-manager-send-admin-dead-chat-wrap-message",
                ("adminChannelName", Loc.GetString("chat-manager-admin-channel-name")),
                ("userName", (userName)),
                ("message", FormattedMessage.EscapeText(message)));
            _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Admin dead chat from {source}: {message}");
        }
        else
        {
            var playerName = ChatNameLinks ? $"[textlink=\"{FormattedMessage.EscapeStringParameter(Name(source))}\" entity=\"{GetNetEntity(source)}\" color=\"{ChatChannel.Dead.TextColor().ToHex()}\"]" : FormattedMessage.EscapeText(Name(source));
            wrappedMessage = Loc.GetString("chat-manager-send-dead-chat-wrap-message",
                ("deadChannelName", Loc.GetString("chat-manager-dead-channel-name")),
                ("playerName", (playerName)),
                ("message", FormattedMessage.EscapeText(message)));
            _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Dead chat from {source}: {message}");
        }

        _chatManager.ChatMessageToMany(ChatChannel.Dead, message, wrappedMessage, source, hideChat, true, clients.ToList(), author: player.UserId);
    }
}
