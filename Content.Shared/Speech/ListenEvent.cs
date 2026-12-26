namespace Content.Shared.Speech;

public sealed class ListenEvent : EntityEventArgs
{
    public readonly string Message;
    public readonly EntityUid Source;
    public readonly string? LanguageId;
    public readonly string? LanguageObfuscatedMessage;

    public ListenEvent(string message, EntityUid source)
        : this(message, source, null, null)
    {
    }

    public ListenEvent(string message, EntityUid source, string? languageId)
        : this(message, source, languageId, null)
    {
    }

    public ListenEvent(string message, EntityUid source, string? languageId, string? languageObfuscatedMessage)
    {
        Message = message;
        Source = source;
        LanguageId = languageId;
        LanguageObfuscatedMessage = languageObfuscatedMessage;
    }
}

public sealed class ListenAttemptEvent : CancellableEntityEventArgs
{
    public readonly EntityUid Source;

    public ListenAttemptEvent(EntityUid source)
    {
        Source = source;
    }
}
