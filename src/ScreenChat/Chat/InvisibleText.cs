using System.Text;

namespace ScreenChat.Chat;

/// <summary>
/// Caracteres que o navegador esconde (Default_Ignorable_Code_Point do Unicode), mas que o
/// WPF desenha como quadradinho ou espaço largo. Nomes do TikTok usam muito para "enfeitar".
/// </summary>
internal static class InvisibleText
{
    public static string Strip(string value)
    {
        if (!value.EnumerateRunes().Any(IsIgnorable)) return value;

        var result = new StringBuilder(value.Length);
        foreach (var rune in value.EnumerateRunes())
        {
            if (!IsIgnorable(rune)) result.Append(rune.ToString());
        }

        return result.ToString();
    }

    /// <summary>Sobra algo visível depois de tirar os invisíveis e os espaços?</summary>
    public static bool IsBlank(string? value) => string.IsNullOrWhiteSpace(value) || string.IsNullOrWhiteSpace(Strip(value));

    private static bool IsIgnorable(Rune rune) => rune.Value switch
    {
        0x00AD or 0x034F or 0x061C or 0x3164 or 0xFEFF or 0xFFA0 => true,
        >= 0x115F and <= 0x1160 => true,
        >= 0x17B4 and <= 0x17B5 => true,
        >= 0x180B and <= 0x180F => true,
        >= 0x200B and <= 0x200F => true,
        >= 0x202A and <= 0x202E => true,
        >= 0x2060 and <= 0x206F => true,
        >= 0xFE00 and <= 0xFE0F => true,
        >= 0xFFF0 and <= 0xFFF8 => true,
        >= 0x1BCA0 and <= 0x1BCA3 => true,
        >= 0x1D173 and <= 0x1D17A => true,
        >= 0xE0000 and <= 0xE0FFF => true,
        _ => false
    };
}
