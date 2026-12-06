namespace ScreenChat.Services;

/// <summary>Cores em texto "#RRGGBB", como o campo de cor das configurações grava.</summary>
public static class ColorText
{
    /// <summary>Aceita "#RGB" e "#RRGGBB", com ou sem "#"; devolve sempre "#RRGGBB" em maiúsculas.</summary>
    public static bool TryNormalize(string? text, out string normalized)
    {
        normalized = "";
        var value = (text ?? "").Trim().TrimStart('#');

        if (value.Length == 3) value = string.Concat(value.Select(c => $"{c}{c}"));
        if (value.Length != 6 || !value.All(char.IsAsciiHexDigit)) return false;

        normalized = "#" + value.ToUpperInvariant();
        return true;
    }
}
