using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ScreenChat.Chat;

namespace ScreenChat.Views;

/// <summary>Emote dentro do texto: baixa e decodifica uma vez, anima se for GIF e vira texto se falhar.</summary>
internal static class EmoteImage
{
    // O dobro do tamanho exibido basta para telas com escala de até 200%
    private const int MaxPixels = 60;

    // Só a thread da interface mexe aqui; cada entrada serve todas as cópias do emote
    private static readonly Dictionary<string, Task<Action<Image>>> Cache = [];

    /// <returns>O emote e um espaço vazio do mesmo tamanho, para a camada do contorno.</returns>
    public static (InlineUIContainer Picture, InlineUIContainer Space) Create(EmotePart emote, double size)
    {
        var image = new Image
        {
            Width = size,
            Height = size,
            Margin = new Thickness(2, 0, 2, 0),
            ToolTip = emote.Name
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);

        var container = new InlineUIContainer(image) { BaselineAlignment = BaselineAlignment.Center };
        var space = new InlineUIContainer(new Border { Width = size, Height = size, Margin = image.Margin })
        {
            BaselineAlignment = BaselineAlignment.Center
        };

        _ = ShowAsync(container, space, image, emote);
        return (container, space);
    }

    private static async Task ShowAsync(
        InlineUIContainer container, InlineUIContainer space, Image image, EmotePart emote)
    {
        try
        {
            if (!Cache.TryGetValue(emote.Url, out var loading))
            {
                if (Cache.Count > 300) Cache.Clear();
                Cache[emote.Url] = loading = LoadAsync(emote.Url);
            }

            (await loading)(image);
        }
        catch (Exception error)
        {
            Trace.TraceWarning($"Emote {emote.Url}: {error.Message}");
            Cache.Remove(emote.Url);
            // Nas duas camadas, para continuarem alinhadas
            container.Child = new TextBlock { Text = emote.Name };
            space.Child = new TextBlock { Text = emote.Name };
        }
    }

    /// <summary>Devolve o que fazer com cada imagem que for exibir este emote.</summary>
    private static async Task<Action<Image>> LoadAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("endereço de emote inválido");

        var bytes = await Http.Client.GetByteArrayAsync(uri);

        if (bytes is [(byte)'G', (byte)'I', (byte)'F', ..])
        {
            var frames = await Task.Run(() => GifFrames.Decode(bytes, MaxPixels));
            return new SharedAnimation(frames).Attach;
        }

        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = new MemoryStream(bytes, writable: false);
        bitmap.EndInit();
        bitmap.Freeze();
        return image => image.Source = bitmap;
    }
}
