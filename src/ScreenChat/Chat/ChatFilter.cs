using ScreenChat.Services;

namespace ScreenChat.Chat;

/// <summary>Decide quais mensagens não aparecem: bots e usuários ignorados, em qualquer plataforma.</summary>
public sealed class ChatFilter(AppConfig config)
{
    private readonly HashSet<string> _names = new(
        config.IgnoredBots.Concat(config.IgnoredUsers).Select(Normalize), StringComparer.Ordinal);

    /// <summary>Avisos do próprio app nunca são bloqueados.</summary>
    public bool Blocks(ChatMessage message) =>
        !message.IsSystem &&
        (_names.Contains(Normalize(message.Author)) ||
         message.Login is { Length: > 0 } login && _names.Contains(Normalize(login)));

    /// <summary>Minúsculas e sem o "@": "@Nightbot" e "nightbot" são o mesmo nome.</summary>
    public static string Normalize(string name) => name.Trim().TrimStart('@').Trim().ToLowerInvariant();

    /// <summary>Limpa a lista digitada: sem vazios nem repetidos, mantendo a ordem.</summary>
    public static List<string> NormalizeNames(IEnumerable<string?> names) =>
        names.Where(name => name is not null).Select(name => Normalize(name!))
            .Where(name => name.Length > 0).Distinct().ToList();
}
