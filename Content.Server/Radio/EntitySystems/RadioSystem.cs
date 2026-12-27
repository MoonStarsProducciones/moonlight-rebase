using Content.Server.Administration.Logs;
using Content.Server.Chat.Systems;
using Content.Server.Power.Components;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Moonlight.Language;
using Content.Shared.Moonlight.Language.Systems;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Radio.EntitySystems;
using Content.Shared.Speech;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Replays;
using Robust.Shared.Utility;

namespace Content.Server.Radio.EntitySystems;

/// <inheritdoc/>
public sealed partial class RadioSystem : SharedRadioSystem
{
    [Dependency] private INetManager _netMan = default!;
    [Dependency] private IReplayRecordingManager _replay = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private LanguageSystem _language = default!;
    [Dependency] private EntityQuery<TelecomExemptComponent> _exemptQuery = default!;

    // set used to prevent radio feedback loops.
    private readonly HashSet<string> _messages = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<IntrinsicRadioReceiverComponent, RadioReceiveEvent>(OnIntrinsicReceive);
        SubscribeLocalEvent<IntrinsicRadioTransmitterComponent, EntitySpokeEvent>(OnIntrinsicSpeak);
    }

    private void OnIntrinsicSpeak(EntityUid uid, IntrinsicRadioTransmitterComponent component, EntitySpokeEvent args)
    {
        if (args.Channel != null && component.Channels.Contains(args.Channel.ID))
        {
            SendRadioMessage(uid, args.Message, args.Channel, uid, languageId: args.LanguageId);
            args.Channel = null; // prevent duplicate messages from other listeners.
        }
    }

    private void OnIntrinsicReceive(EntityUid uid, IntrinsicRadioReceiverComponent component, ref RadioReceiveEvent args)
    {
        if (TryComp(uid, out ActorComponent? actor))
        {
            var msg = args.ChatMsg;
            if (args.LanguageId is { } languageId &&
                args.ObfuscatedChatMsg is { } obfuscated &&
                !_language.CanUnderstand(uid, languageId))
            {
                msg = obfuscated;
            }

            _netMan.ServerSendMessage(msg, actor.PlayerSession.Channel);
        }
    }

    /// <inheritdoc/>
    public override void SendRadioMessage(EntityUid messageSource, string message, RadioChannelPrototype channel, EntityUid radioSource, bool escapeMarkup = true, string? languageId = null)
    {
        // TODO if radios ever garble / modify messages, feedback-prevention needs to be handled better than this.
        if (!_messages.Add(message))
            return;

        var evt = new TransformSpeakerNameEvent(messageSource, MetaData(messageSource).EntityName);
        RaiseLocalEvent(messageSource, evt);

        var name = evt.VoiceName;
        name = _chat.ChatNameLinks ? $"[textlink=\"{FormattedMessage.EscapeStringParameter(name)}\" entity=\"{GetNetEntity(messageSource)}\" color=\"{channel.Color.ToHex()}\"]" : FormattedMessage.EscapeText(name);

        var speech = evt.SpeechVerb != null && ProtoMan.Resolve(evt.SpeechVerb, out var evntProto)
            ? evntProto
            : _chat.GetSpeechVerb(messageSource, message);

        var language = languageId != null && _language.TryGetLanguage(languageId, out var resolvedLanguage)
            ? resolvedLanguage
            : _language.GetLanguage(messageSource);

        var verb = LanguagePresentation.ResolveVerb(language, speech, _random);
        var fontId = LanguagePresentation.ResolveFontId(language, speech);
        var fontSize = LanguagePresentation.ResolveFontSize(language, speech);

        var content = escapeMarkup
            ? FormattedMessage.EscapeText(message)
            : message;

        var wrappedMessage = WrapRadioMessage(language, channel, speech.Bold, name, content, verb, fontId, fontSize);

        // most radios are relayed to chat, so lets parse the chat message beforehand
        var chat = new ChatMessage(
            ChatChannel.Radio,
            message,
            wrappedMessage,
            NetEntity.Invalid,
            null);
        var chatMsg = new MsgChatMessage { Message = chat };

        MsgChatMessage? obfuscatedChatMsg = null;
        if (!LanguagePresentation.IsDefaultFastPath(language))
        {
            var obfuscated = _language.ObfuscateSpeech(message, language);
            var obfuscatedContent = escapeMarkup
                ? FormattedMessage.EscapeText(obfuscated)
                : obfuscated;
            var obfuscatedWrappedMessage = WrapRadioMessage(language, channel, speech.Bold, name, obfuscatedContent, verb, fontId, fontSize);
            var obfuscatedChat = new ChatMessage(
                ChatChannel.Radio,
                obfuscated,
                obfuscatedWrappedMessage,
                NetEntity.Invalid,
                null);
            obfuscatedChatMsg = new MsgChatMessage { Message = obfuscatedChat };
        }

        var ev = new RadioReceiveEvent(message, messageSource, channel, radioSource, chatMsg, obfuscatedChatMsg, language.ID);

        var sendAttemptEv = new RadioSendAttemptEvent(channel, radioSource);
        RaiseLocalEvent(ref sendAttemptEv);
        RaiseLocalEvent(radioSource, ref sendAttemptEv);
        var canSend = !sendAttemptEv.Cancelled;

        var sourceMapId = Transform(radioSource).MapID;
        var hasActiveServer = HasActiveServer(sourceMapId, channel.ID);
        var sourceServerExempt = _exemptQuery.HasComp(radioSource);

        var radioQuery = EntityQueryEnumerator<ActiveRadioComponent, TransformComponent>();
        while (canSend && radioQuery.MoveNext(out var receiver, out var radio, out var transform))
        {
            if (!radio.ReceiveAllChannels)
            {
                if (!radio.Channels.Contains(channel.ID) || (TryComp<IntercomComponent>(receiver, out var intercom) &&
                                                             !intercom.SupportedChannels.Contains(channel.ID)))
                    continue;
            }

            if (!channel.LongRange && transform.MapID != sourceMapId && !radio.GlobalReceive)
                continue;

            // don't need telecom server for long range channels or handheld radios and intercoms
            var needServer = !channel.LongRange && !sourceServerExempt;
            if (needServer && !hasActiveServer)
                continue;

            // check if message can be sent to specific receiver
            var attemptEv = new RadioReceiveAttemptEvent(channel, radioSource, receiver);
            RaiseLocalEvent(ref attemptEv);
            RaiseLocalEvent(receiver, ref attemptEv);
            if (attemptEv.Cancelled)
                continue;

            // send the message
            RaiseLocalEvent(receiver, ref ev);
        }

        if (name != Name(messageSource))
            _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Radio message from {ToPrettyString(messageSource):user} as {name} on {channel.LocalizedName}: {message}");
        else
            _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Radio message from {ToPrettyString(messageSource):user} on {channel.LocalizedName}: {message}");

        _replay.RecordServerMessage(chat);
        _messages.Remove(message);
    }

    private string WrapRadioMessage(
        LanguagePrototype language,
        RadioChannelPrototype channel,
        bool bold,
        string name,
        string content,
        string verb,
        string fontId,
        int fontSize)
    {
        var displayName = LanguagePresentation.AppendVisibleLanguageTag(name, language);

        if (LanguagePresentation.IsDefaultFastPath(language))
        {
            return Loc.GetString(bold ? "chat-radio-message-wrap-bold" : "chat-radio-message-wrap",
                ("color", channel.Color),
                ("fontType", fontId),
                ("fontSize", fontSize),
                ("verb", verb),
                ("channel", $"\\[{channel.LocalizedName}\\]"),
                ("name", displayName),
                ("message", content));
        }

        var languageColor = language.SpeechOverride.Color ?? channel.Color;
        return Loc.GetString(bold ? "chat-radio-message-wrap-bold-language" : "chat-radio-message-wrap-language",
            ("color", channel.Color),
            ("languageColor", languageColor.ToHex()),
            ("fontType", fontId),
            ("fontSize", fontSize),
            ("verb", verb),
            ("channel", $"\\[{channel.LocalizedName}\\]"),
            ("name", displayName),
            ("message", content));
    }

    /// <inheritdoc cref="TelecomServerComponent"/>
    private bool HasActiveServer(MapId mapId, string channelId)
    {
        var servers = EntityQuery<TelecomServerComponent, EncryptionKeyHolderComponent, ApcPowerReceiverComponent, TransformComponent>();
        foreach (var (_, keys, power, transform) in servers)
        {
            if (transform.MapID == mapId &&
                power.Powered &&
                keys.Channels.Contains(channelId))
            {
                return true;
            }
        }
        return false;
    }
}
