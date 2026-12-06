using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Emoji.Wpf;
using ScreenChat.Chat;
using ScreenChat.Services;
using Image = System.Windows.Controls.Image;
using TextBlock = System.Windows.Controls.TextBlock;

namespace ScreenChat.Views;

/// <summary>Uma linha do chat: logo da plataforma, nome colorido e mensagem com contorno.</summary>
internal sealed class MessageView : Border
{
    private static readonly Dictionary<ChatPlatform, BitmapImage> Logos = new()
    {
        [ChatPlatform.Twitch] = Logo("twitch.png"),
        [ChatPlatform.Kick] = Logo("kick.png"),
        [ChatPlatform.YouTube] = Logo("youtube.png"),
        [ChatPlatform.TikTok] = Logo("tiktok.png")
    };

    // Cores das marcas, para o círculo que substitui o logo
    private static readonly Dictionary<ChatPlatform, Brush> Dots = new()
    {
        [ChatPlatform.Twitch] = Frozen("#9146FF"),
        [ChatPlatform.Kick] = Frozen("#53FC18"),
        [ChatPlatform.YouTube] = Frozen("#FF0000"),
        [ChatPlatform.TikTok] = Frozen("#FE2C55")
    };

    public ChatMessage Message { get; }

    public MessageView(ChatMessage message, AppConfig config)
    {
        Message = message;
        CornerRadius = new CornerRadius(4);
        Margin = new Thickness(0, 4, 0, 4);

        // Duas cópias do texto: a de trás só carrega o contorno e nunca muda; a da frente
        // tem os emotes. Assim um emote animado não obriga a recalcular os borrões a cada quadro.
        var text = CreateText(config);
        var outline = CreateText(config);

        text.Inlines.Add(new Run($"{message.Author}: ") { Foreground = ToBrush(message.Color) });
        outline.Inlines.Add(new Run($"{message.Author}: ") { Foreground = ToBrush(message.Color) });

        foreach (var part in message.Parts)
        {
            switch (part)
            {
                case TextPart plain:
                    AddText(text.Inlines, plain.Text, config.FontSize);
                    AddText(outline.Inlines, plain.Text, config.FontSize);
                    break;
                case EmotePart emote:
                    var (picture, space) = EmoteImage.Create(
                        emote, emote.ThirdParty || message.Platform == ChatPlatform.Twitch ? 30 : 24);
                    text.Inlines.Add(picture);
                    outline.Inlines.Add(space);
                    break;
            }
        }

        var margin = new Thickness(0, Math.Max(0, (config.FontSize * 1.33 - 16) / 2), 8, 0);
        FrameworkElement logo;
        if (config.PlatformColorDot)
        {
            logo = new Ellipse { Width = 16, Height = 16, Fill = Dots[message.Platform] };
        }
        else
        {
            logo = new Image { Source = Logos[message.Platform], Width = 16, Height = 16 };
            RenderOptions.SetBitmapScalingMode(logo, BitmapScalingMode.HighQuality);
        }

        logo.Margin = margin;
        logo.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(logo, Dock.Left);

        var row = new DockPanel();
        row.Children.Add(logo);
        // Duas sombras sem deslocamento fazem o contorno escuro que mantém o texto legível sobre o jogo
        var layers = new Grid();
        layers.Children.Add(new Border
        {
            CacheMode = new BitmapCache { SnapsToDevicePixels = true },
            Child = new Border { Effect = Outline(), Child = new Border { Effect = Outline(), Child = outline } }
        });
        layers.Children.Add(text);
        row.Children.Add(layers);
        Child = row;
    }

    private static TextBlock CreateText(AppConfig config) => new()
    {
        TextWrapping = TextWrapping.Wrap,
        Foreground = Brushes.White,
        FontFamily = new FontFamily("Segoe UI"),
        FontSize = config.FontSize,
        FontWeight = FontWeight.FromOpenTypeWeight(config.FontWeight)
    };

    private static void AddText(InlineCollection inlines, string value, double fontSize)
    {
        value = value.ReplaceLineEndings(" ");
        var position = 0;

        foreach (System.Text.RegularExpressions.Match match in EmojiData.MatchOne.Matches(value))
        {
            if (match.Index > position) inlines.Add(new Run(value[position..match.Index]));
            inlines.Add(ColorEmoji(match.Value, fontSize));
            position = match.Index + match.Length;
        }

        if (position < value.Length) inlines.Add(new Run(value[position..]));
    }

    // O Emoji.Wpf tinge a imagem com a cor do texto: herdando o branco, o emoji vira
    // uma silhueta na tela. Com preto o tingimento fica neutro e as cores aparecem.
    private static EmojiInline ColorEmoji(string value, double fontSize) =>
        new() { Text = value, FontSize = fontSize, Foreground = Brushes.Black };

    private static DropShadowEffect Outline() => new()
    {
        ShadowDepth = 0,
        BlurRadius = 3,
        Color = Colors.Black,
        Opacity = 1
    };

    private static Brush ToBrush(string color)
    {
        try
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
            brush.Freeze();
            return brush;
        }
        catch (FormatException)
        {
            return Brushes.White;
        }
    }

    private static Brush Frozen(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    private static BitmapImage Logo(string file)
    {
        var image = new BitmapImage(new Uri($"pack://application:,,,/Assets/{file}"));
        image.Freeze();
        return image;
    }
}
