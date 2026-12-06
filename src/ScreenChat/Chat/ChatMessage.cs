namespace ScreenChat.Chat;

public enum ChatPlatform
{
    Twitch,
    Kick,
    YouTube
}

public abstract record MessagePart;

public sealed record TextPart(string Text) : MessagePart;

/// <summary>Emote exibido como imagem; <paramref name="Name"/> é o texto usado se a imagem falhar.</summary>
public sealed record EmotePart(string Name, string Url) : MessagePart;

/// <param name="IsSystem">Avisos do próprio app (conexão, ajuda): não tocam o alerta.</param>
public sealed record ChatMessage(
    ChatPlatform Platform,
    string Author,
    string Color,
    IReadOnlyList<MessagePart> Parts,
    bool IsSystem = false)
{
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;

    public static ChatMessage System(ChatPlatform platform, string author, string color, string text) =>
        new(platform, author, color, [new TextPart(text)], IsSystem: true);
}
