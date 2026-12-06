namespace ScreenChat.Chat;

public enum ChatPlatform
{
    Twitch,
    Kick,
    YouTube,
    TikTok
}

public abstract record MessagePart;

public sealed record TextPart(string Text) : MessagePart;

/// <summary>Emote exibido como imagem; <paramref name="Name"/> é o texto usado se a imagem falhar.</summary>
/// <param name="ThirdParty">Emote do 7TV ou BetterTTV, maior que os nativos de Kick e YouTube.</param>
public sealed record EmotePart(string Name, string Url, bool ThirdParty = false) : MessagePart;

/// <param name="IsSystem">Avisos do próprio app (conexão, ajuda): não tocam o alerta.</param>
public sealed record ChatMessage(
    ChatPlatform Platform,
    string Author,
    string Color,
    IReadOnlyList<MessagePart> Parts,
    bool IsSystem = false)
{
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;

    /// <summary>Nome de usuário (login) quando difere do nome exibido; o filtro de ignorados olha os dois.</summary>
    public string? Login { get; init; }

    /// <summary>ID do canal na Twitch (tag "room-id"); serve para buscar os emotes do canal.</summary>
    public string? RoomId { get; init; }

    public static ChatMessage System(ChatPlatform platform, string author, string color, string text) =>
        new(platform, author, color, [new TextPart(text)], IsSystem: true);
}
